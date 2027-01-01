//! 协作轻量端后台：邀请码解析、EasyTier 进程管理、RPC 轮询、端口转发、
//! 语言探测与自动配对。与 PowerShell 版逐行对齐。

use crate::dpapi;
use crate::model::{Cmd, Kind, Model, Phase, Shared};
use base64::Engine as _;
use chrono::Local;
use regex::Regex;
use serde::{Deserialize, Serialize};
use serde_json::Value;
use std::collections::HashMap;
use std::fs;
use std::net::TcpListener;
use std::io::{Read, Write};
use std::time::Instant;
use std::path::{Path, PathBuf};
use std::process::{Child, Command, Stdio};
use std::sync::mpsc::{self, Receiver, Sender, TryRecvError};
use std::sync::{Arc, Mutex};
use std::thread;
use std::time::Duration;
use wait_timeout::ChildExt;

#[cfg(windows)]
use std::os::windows::process::CommandExt;

const ALPHABET: &str = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
const HOST_PREFIX: &str = "ayaka-host-";
const COLLAB_DOMAIN: &str = "collab.ayaka.local";
const PASSWORD_CHARS: &str = "ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789";
const BUILT_IN_NODES: [&str; 5] = [
    "tcp://225284.xyz:11010",
    "tcp://easytier.weiai.org.cn:11010",
    "udp://et.basd1.de:11010",
    "wss://et.chinokou.cn",
    "https://et-public.lctn.top",
];
#[cfg(windows)]
const CREATE_NO_WINDOW: u32 = 0x0800_0000;

// ==================== 对外句柄 ====================

pub struct Backend {
    shared: Shared,
    tx: Option<Sender<Cmd>>,
    handle: Option<thread::JoinHandle<()>>,
}

impl Backend {
    pub fn start(base_dir: PathBuf) -> Self {
        let shared: Shared = Arc::new(Mutex::new(Model::default()));
        let (tx, rx) = mpsc::channel();
        let shared2 = shared.clone();
        let handle = thread::spawn(move || BackendThread::new(base_dir, shared2, rx).run());
        Self {
            shared,
            tx: Some(tx),
            handle: Some(handle),
        }
    }

    pub fn finished(&self) -> bool {
        self.handle.as_ref().is_none_or(|worker| worker.is_finished())
    }

    pub fn shared(&self) -> Shared {
        self.shared.clone()
    }

    pub fn send(&self, cmd: Cmd) {
        if let Some(tx) = &self.tx {
            let _ = tx.send(cmd);
        }
    }

    pub fn stop(&mut self) {
        // 丢弃发送端 → 后台线程 try_recv 收到 Disconnected 后清理并退出
        self.tx.take();
        if let Some(handle) = self.handle.take() {
            let _ = handle.join();
        }
    }
}

impl Drop for Backend {
    fn drop(&mut self) {
        self.stop();
    }
}

// ==================== 后台线程 ====================

#[derive(Clone, Copy, PartialEq, Eq)]
enum PairStage {
    None,
    Prepare,
    Csrf,
    Register,
    Login,
}

struct CliResult {
    ok: bool,
    output: String,
    error: String,
}

struct Peer {
    hostname: String,
    ipv4: String,
    cost: String,
    lat_ms: Option<f64>,
}

struct BackendThread {
    base_dir: PathBuf,
    core_exe: PathBuf,
    cli_exe: PathBuf,
    shared: Shared,
    rx: Receiver<Cmd>,

    core: Option<Child>,
    rpc_port: u16,
    config_path: Option<PathBuf>,

    invite: String,
    display_name: String,
    host_ipv4: String,
    host_hostname: String,
    main_port: u16,
    port_count: u16,
    forwards: Vec<(u16, u16)>,
    languages: Vec<(String, u16)>,

    phase: Phase,
    tick: u32,
    find_attempts: u32,
    forward_index: usize,
    forward_retry: u32,
    probe_index: usize,
    host_miss: u32,

    pair_stage: PairStage,
    pair_wait_ticks: u32,
    csrf_attempts: u32,
    csrf: String,
    email: String,
    password: String,
    need_register: bool,
    reuse_previous: bool,
    retry_previous: bool,

    http: Http,
    grant: Option<BrowserGrant>,
    paired: bool,
}

impl BackendThread {
    fn new(base_dir: PathBuf, shared: Shared, rx: Receiver<Cmd>) -> Self {
        let dir = crate::component_dir();
        let core_exe = dir.join(format!("easytier-core{}", std::env::consts::EXE_SUFFIX));
        let cli_exe = dir.join(format!("easytier-cli{}", std::env::consts::EXE_SUFFIX));
        Self {
            base_dir,
            core_exe,
            cli_exe,
            shared,
            rx,
            core: None,
            rpc_port: 0,
            config_path: None,
            invite: String::new(),
            display_name: String::new(),
            host_ipv4: String::new(),
            host_hostname: String::new(),
            main_port: 0,
            port_count: 0,
            forwards: Vec::new(),
            languages: Vec::new(),
            phase: Phase::Idle,
            tick: 0,
            find_attempts: 0,
            forward_index: 0,
            forward_retry: 0,
            probe_index: 0,
            host_miss: 0,
            pair_stage: PairStage::None,
            pair_wait_ticks: 0,
            csrf_attempts: 0,
            csrf: String::new(),
            email: String::new(),
            password: String::new(),
            need_register: false,
            reuse_previous: false,
            retry_previous: false,
            http: Http::new(),
            grant: None,
            paired: false,
        }
    }

    fn run(mut self) {
        self.log(format!(
            "Ayaka 协作轻量端 v{} 已启动",
            env!("CARGO_PKG_VERSION")
        ));
        if self.core_exe.is_file() && self.cli_exe.is_file() {
            self.log("网络组件就绪");
        } else {
            self.log("请检查 easytier 目录中的 easytier-core 和 easytier-cli");
        }

        let mut loop_ticks = 0u32;
        loop {
            match self.rx.try_recv() {
                Ok(cmd) => self.handle(cmd),
                Err(TryRecvError::Empty) => {}
                Err(TryRecvError::Disconnected) => break,
            }
            thread::sleep(Duration::from_millis(100));
            if let Some(grant) = &self.grant {
                if grant.serve() { self.grant = None; }
            }
            loop_ticks += 1;
            if loop_ticks % 5 == 0 {
                self.step();
            }
        }
        self.stop_network(true);
        self.reset_pair_state();
    }

    // ---------- 模型更新 ----------

    fn update<F: FnOnce(&mut Model)>(&self, f: F) {
        if let Ok(mut model) = self.shared.lock() {
            f(&mut model);
        }
    }

    fn log(&self, text: impl Into<String>) {
        let line = format!("[{}] {}", Local::now().format("%H:%M:%S"), text.into());
        self.update(|m| {
            m.logs.push(line);
            if m.logs.len() > 500 {
                m.logs.remove(0);
            }
        });
    }

    fn set_phase(&mut self, phase: Phase) {
        self.phase = phase;
        self.update(|m| m.phase = phase);
    }

    fn set_status(&self, text: impl Into<String>, kind: Kind) {
        let text = text.into();
        self.update(|m| {
            m.status = text;
            m.status_kind = kind;
        });
    }

    // ---------- 命令 ----------

    fn handle(&mut self, cmd: Cmd) {
        match cmd {
            Cmd::Join { code, name } if matches!(self.phase, Phase::Idle | Phase::Error) => self.join(code, name),
            Cmd::Join { .. } => {},
            Cmd::Open(port) => self.open_browser(port, None),
            Cmd::Grant(port, reply) => self.open_browser(port, Some(reply)),
            Cmd::Disconnect => self.reset_to_idle(),
            Cmd::RetryPair { name } => self.retry_pair(name),
        }
    }

    fn join(&mut self, code: String, name: String) {
        if self.core.is_some() {
            self.stop_network(true);
        }
        self.reset_pair_state();
        self.display_name = name;

        if !self.core_exe.is_file() || !self.cli_exe.is_file() {
            self.set_phase(Phase::Error);
            self.set_status(
                format!(
                    "请在 {} 目录中安装 easytier-core 和 easytier-cli。",
                    self.core_exe.parent().unwrap().display()
                ),
                Kind::Error,
            );
            return;
        }

        let Some(digits) = find_invite(&code) else {
            self.set_phase(Phase::Error);
            self.set_status(
                "邀请码无效，请检查后重新输入（形如 A/XXXX-XXXX-XXXX-XXXX）。",
                Kind::Error,
            );
            return;
        };

        self.invite = digits.clone();
        self.prepare_account();
        self.log("邀请码校验通过");

        let work_dir = self.base_dir.join("sessions");
        if let Err(e) = fs::create_dir_all(&work_dir) {
            self.fail(format!("创建临时目录失败：{}", e));
            return;
        }

        let config = work_dir.join(format!("{}.toml", random_hex(16)));
        if let Err(e) = crate::write_private(&config, self.guest_toml().as_bytes()) {
            self.fail(format!("写入网络配置失败：{}", e));
            return;
        }
        self.config_path = Some(config.clone());
        self.rpc_port = free_port();

        let mut command = Command::new(&self.core_exe);
        command
            .arg("-c")
            .arg(&config)
            .arg("-r")
            .arg(format!("127.0.0.1:{}", self.rpc_port))
            .arg("--multi-thread")
            .stdout(Stdio::null())
            .stderr(Stdio::null());
        if let Some(dir) = self.core_exe.parent() {
            command.current_dir(dir);
        }
        #[cfg(windows)]
        {
            command.creation_flags(CREATE_NO_WINDOW);
        }

        match command.spawn() {
            Ok(child) => self.core = Some(child),
            Err(e) => {
                self.config_path = None;
                let _ = fs::remove_file(&config);
                self.fail(format!("网络组件启动失败：{}", e));
                return;
            }
        }

        self.tick = 0;
        self.set_phase(Phase::WaitCore);
        self.set_status("正在启动虚拟网络…", Kind::Normal);
        self.update(|m| {
            m.network.clear();
            m.languages.clear();
            m.open_port = None;
        });
        self.log(format!("已启动网络组件（RPC 127.0.0.1:{}）", self.rpc_port));
    }

    fn open_browser(&mut self, port: u16, reply: Option<Sender<String>>) {
        if self.phase != Phase::Ready || !self.languages.iter().any(|(_, p)| *p == port) {
            return;
        }
        self.grant = None;
        let mut url = format!("http://127.0.0.1:{port}/project");
        if self.paired {
            if let Some(sid) = self.http.cookies.get("overleaf.sid") {
                match BrowserGrant::new(port, sid) {
                    Ok(grant) => {
                        url = grant.url();
                        self.grant = Some(grant);
                    }
                    Err(_) => self.log("本机登录跳转不可用，请在浏览器中登录。"),
                }
            }
        }
        if let Some(sender) = reply {
            let _ = sender.send(url);
        } else if crate::open_url(&url).is_err() {
            self.grant = None;
            self.set_status("无法打开默认浏览器，请检查系统设置。", Kind::Error);
        }
    }

    fn retry_pair(&mut self, name: String) {
        if self.phase != Phase::Ready {
            return;
        }
        // 修改开户名后重新发布成员信息，避免房主复制到旧邮箱。
        if self.need_register && sanitize_name(&name) != sanitize_name(&self.display_name) {
            self.join(self.invite.clone(), name);
            return;
        }
        let retry_previous = self.retry_previous;
        self.reset_pair_state();
        self.retry_previous = retry_previous;
        self.display_name = name;
        self.set_phase(Phase::Pair);
        self.pair_stage = PairStage::Prepare;
        self.pair_wait_ticks = 0;
        self.csrf_attempts = 0;
        self.csrf.clear();
        self.update(|m| {
            m.pair_info.clear();
            m.pair_kind = Kind::Normal;
            m.retry_visible = false;
            m.status = "正在重试协作账号配对…".to_string();
            m.status_kind = Kind::Normal;
        });
        self.log("重试协作账号配对");
    }

    // ---------- 状态机 ----------

    fn step(&mut self) {
        self.tick = self.tick.wrapping_add(1);
        match self.phase {
            Phase::WaitCore => {
                if let Some(code) = self.core_exit_code() {
                    self.fail(format!("网络组件异常退出（退出码 {}）", code));
                    return;
                }
                if self.tick >= 2 {
                    self.set_phase(Phase::FindHost);
                    self.find_attempts = 0;
                    self.set_status(
                        "正在寻找房主…（首次连接公共节点可能需要十几秒）",
                        Kind::Normal,
                    );
                }
            }
            Phase::FindHost => {
                if let Some(code) = self.core_exit_code() {
                    self.fail(format!("网络组件异常退出（退出码 {}）", code));
                    return;
                }
                self.find_attempts += 1;
                let peers = self.get_peers();
                let mut host: Option<Peer> = None;
                if let Some(peers) = &peers {
                    for p in peers {
                        if p.hostname.starts_with(HOST_PREFIX) && !p.ipv4.is_empty() {
                            host = Some(Peer {
                                hostname: p.hostname.clone(),
                                ipv4: p.ipv4.clone(),
                                cost: p.cost.clone(),
                                lat_ms: p.lat_ms,
                            });
                            break;
                        }
                    }
                }
                if let Some(p) = host {
                    let re = Regex::new(&format!(r"^{}(\d+)-(\d+)$", regex::escape(HOST_PREFIX)))
                        .expect("hostname regex");
                    let Some(caps) = re.captures(&p.hostname) else {
                        self.fail(format!("房主端口信息解析失败：{}", p.hostname));
                        return;
                    };
                    let main_port: u32 = caps[1].parse().unwrap_or(0);
                    let port_count: u32 = caps[2].parse().unwrap_or(0);
                    if main_port == 0
                        || main_port > 65535
                        || port_count == 0
                        || port_count > 18
                        || main_port + port_count - 1 > 65535
                    {
                        self.fail(format!("房主端口信息非法：{}", p.hostname));
                        return;
                    }
                    self.main_port = main_port as u16;
                    self.port_count = port_count as u16;
                    self.host_hostname = p.hostname.clone();
                    self.host_ipv4 = p.ipv4.clone();
                    self.set_phase(Phase::Forward);
                    self.forward_index = 0;
                    self.forward_retry = 0;
                    self.set_status("已找到房主，正在建立端口转发…", Kind::Normal);
                    self.log(format!(
                        "找到房主：{}（{}），共 {} 个端口",
                        p.hostname, p.ipv4, self.port_count
                    ));
                    return;
                }
                if self.find_attempts >= 60 {
                    self.fail("未能找到房主（已等待 30 秒）。请确认邀请码正确且房主已开启协作。");
                    return;
                }
                if self.find_attempts % 4 == 0 {
                    let nodes = self.connected_node_count();
                    let text = if nodes > 0 {
                        format!("已连接 {} 个公共中转节点，正在等待房主上线…", nodes)
                    } else {
                        "正在连接公共节点…（若长时间无进展请检查网络或放行防火墙）".to_string()
                    };
                    self.update(|m| m.network = text);
                }
            }
            Phase::Forward => {
                if let Some(code) = self.core_exit_code() {
                    self.fail(format!("网络组件异常退出（退出码 {}）", code));
                    return;
                }
                let i = self.forward_index;
                let remote_u32 = self.main_port as u32 + i as u32;
                if remote_u32 > 65535 {
                    self.fail("房主端口超出范围，无法建立端口转发");
                    return;
                }
                let remote = remote_u32 as u16;
                let local = if port_free(remote) { remote } else { free_port() };
                let target = format!("{}:{}", self.host_ipv4, remote);
                let bind = format!("127.0.0.1:{}", local);
                let result = self.run_cli(&["port-forward", "add", "tcp", &bind, &target]);
                if result.ok {
                    self.log(format!("端口转发：127.0.0.1:{} → {}", local, target));
                    self.forwards.push((local, remote));
                    self.forward_index += 1;
                    self.forward_retry = 0;
                } else {
                    self.forward_retry += 1;
                    self.log(format!(
                        "端口转发失败（{} → {}，第 {} 次）：{}",
                        bind, target, self.forward_retry, result.error
                    ));
                    if self.forward_retry >= 3 {
                        self.fail(format!(
                            "端口转发建立失败（远程端口 {}），请重试",
                            remote
                        ));
                        return;
                    }
                }
                if self.forward_index >= self.port_count as usize {
                    self.set_phase(Phase::Probe);
                    self.probe_index = 0;
                    self.set_status("正在探测服务语言…", Kind::Normal);
                }
            }
            Phase::Probe => {
                if self.probe_index >= self.forwards.len() {
                    self.enter_pair();
                    return;
                }
                let i = self.probe_index;
                let local = self.forwards[i].0;
                if i == 0 {
                    self.languages.push(("English".to_string(), local));
                } else {
                    let url = format!("http://localhost:{}/login", local);
                    let r = self.http.get(&url, Duration::from_secs(3));
                    let mut name = if r.error.is_none() {
                        parse_lang(&r.body)
                    } else {
                        None
                    };
                    if let Some(value) = name.take() {
                        let display = language_display(&value);
                        self.languages.push((display, local));
                    }
                }
                self.probe_index += 1;
                if self.probe_index >= self.forwards.len() {
                    self.enter_pair();
                }
            }
            Phase::Pair => {
                if self.core_exit_code().is_some() {
                    self.fail("网络组件意外退出，协作已中断");
                    return;
                }
                if self.pair_wait_ticks > 0 {
                    self.pair_wait_ticks -= 1;
                    return;
                }
                self.pair_step();
            }
            Phase::Ready => {
                if self.core_exit_code().is_some() {
                    self.fail("网络组件意外退出，协作已中断");
                    return;
                }
                if self.tick % 4 != 0 {
                    return;
                }
                let nodes = self.connected_node_count();
                let peers = self.get_peers();
                let mut host: Option<Peer> = None;
                let mut members = 0u32;
                if let Some(peers) = &peers {
                    for p in peers {
                        if p.ipv4.is_empty() {
                            continue;
                        }
                        if p.cost == "Local" {
                            continue;
                        }
                        members += 1;
                        if p.hostname.starts_with(HOST_PREFIX) {
                            host = Some(Peer {
                                hostname: p.hostname.clone(),
                                ipv4: p.ipv4.clone(),
                                cost: p.cost.clone(),
                                lat_ms: p.lat_ms,
                            });
                        }
                    }
                }
                if let Some(p) = host {
                    self.host_miss = 0;
                    let link = if p.cost == "p2p" { "直连" } else { "中继" };
                    let lat = match p.lat_ms {
                        Some(v) => format!("{:.0}ms", v),
                        None => "—".to_string(),
                    };
                    let text = format!(
                        "已连接 {} 个公共节点 · 网络 {} 位成员 · 房主 {}（{}）· {} · {}",
                        nodes, members, p.hostname, p.ipv4, link, lat
                    );
                    self.update(|m| m.network = text);
                } else {
                    self.host_miss += 1;
                    self.update(|m| {
                        m.network = format!(
                            "已连接 {} 个公共节点 · 暂时未发现房主成员（重连中…）",
                            nodes
                        )
                    });
                    if self.host_miss >= 5 {
                        self.log("连续 10 秒未发现房主成员，可能已掉线");
                    }
                }
            }
            Phase::Idle | Phase::Error => {}
        }
    }

    fn enter_pair(&mut self) {
        self.set_phase(Phase::Pair);
        self.tick = 0;
        self.pair_stage = PairStage::Prepare;
        self.pair_wait_ticks = 0;
        self.csrf_attempts = 0;
        self.csrf.clear();
        let main_port = self.forwards[0].0;
        self.set_status(
            "已加入协作，正在自动创建协作账号…",
            Kind::Success,
        );
        self.update(|m| {
            m.network.clear();
            m.languages = self.languages.clone();
            m.open_port = Some(main_port);
        });
        self.log("端口转发与语言探测完成，开始自动配对协作账号");
    }

    // ---------- 配对子状态机 ----------

    fn prepare_account(&mut self) {
        if let Some((email, password)) = read_credential(&self.base_dir, &self.invite) {
            self.email = email;
            self.password = password;
            self.need_register = false;
            self.log(format!(
                "发现本邀请码的既有协作凭据，直接登录不开户：{}",
                self.email
            ));
        } else {
            let name = sanitize_name(&self.display_name);
            let (guest_id, generated) = get_or_create_guest_id(&self.base_dir);
            if generated {
                self.log(format!(
                    "已生成协作实例标识（guest-id），本实例协作账号后缀固定为 .{}",
                    guest_id
                ));
            }
            self.email = format!("{}.{}@{}", name, guest_id, COLLAB_DOMAIN);
            self.password = generate_password();
            self.need_register = true;
        }
    }

    fn pair_step(&mut self) {
        match self.pair_stage {
            PairStage::Prepare => {
                if self.email.is_empty() {
                    self.prepare_account();
                }
                if self.need_register || self.retry_previous {
                    if let Some(password) = previous_password(
                        &self.base_dir, &self.email, &self.password, confirm_previous_host,
                    ) {
                        self.password = password;
                        self.need_register = false;
                        self.reuse_previous = true;
                    }
                }
                self.retry_previous = false;
                self.csrf_attempts = 0;
                self.pair_stage = PairStage::Csrf;
            }
            PairStage::Csrf => {
                let local = self.forwards[0].0;
                let url = format!("http://localhost:{}/login", local);
                let r = self.http.get(&url, Duration::from_secs(10));
                let token = if r.error.is_none() {
                    parse_csrf(&r.body)
                } else {
                    None
                };
                if let Some(token) = token {
                    self.csrf = token;
                    self.pair_stage = if self.need_register {
                        PairStage::Register
                    } else {
                        PairStage::Login
                    };
                    return;
                }
                if r.code == 0 {
                    self.pair_failed(format!(
                        "无法连接房主服务（http://localhost:{}）：协作转发可能已中断。请确认房主仍在线、网络正常后重试。",
                        local
                    ));
                    return;
                }
                self.csrf_attempts += 1;
                if self.csrf_attempts >= 5 {
                    self.pair_failed(format!(
                        "房主服务已响应但尚未就绪：未能获取登录页的 CSRF 令牌（HTTP {}）。服务可能正在预热，请稍候点击「重试配对」。",
                        r.code
                    ));
                    return;
                }
                self.log(format!(
                    "房主登录页尚未就绪（第 {}/5 次探测失败），2 秒后重试",
                    self.csrf_attempts
                ));
                self.pair_wait_ticks = 4;
            }
            PairStage::Register => {
                let local = self.forwards[0].0;
                let url = format!("http://localhost:{}/register", local);
                let r = self.http.post_form(
                    &url,
                    &[
                        ("_csrf", self.csrf.as_str()),
                        ("email", self.email.as_str()),
                        ("password", self.password.as_str()),
                    ],
                    Duration::from_secs(30),
                );
                if r.code == 0 {
                    self.pair_failed(
                        "无法连接房主服务：协作转发可能已中断。请确认房主仍在线、网络正常后重试。",
                    );
                    return;
                }
                if r.code == 200 {
                    if let Err(e) = write_credential(
                        &self.base_dir,
                        &self.invite,
                        &self.email,
                        &self.password,
                    ) {
                        self.pair_failed(format!(
                            "保存协作账号凭据失败：{}。请检查目录读写权限后点击「重试配对」。",
                            e
                        ));
                        return;
                    }
                    self.log(format!("协作账号注册成功：{}", self.email));
                    self.need_register = false;
                    self.csrf_attempts = 0;
                    self.pair_stage = PairStage::Csrf;
                    return;
                }
                if matches!(r.code, 400 | 409 | 422) && already_registered(&r.body) {
                    self.pair_failed(format!(
                        "协作账号 {} 已在房主服务端存在，但本机没有它的登录凭据，无法自动登录。可任选其一：①联系房主在「账号中心」重置该账号密码；②修改显示名重新开户。",
                        self.email
                    ));
                    return;
                }
                if matches!(r.code, 400 | 409 | 422) {
                    self.pair_failed(format!(
                        "注册协作账号 {} 失败（HTTP {}）。",
                        self.email, r.code
                    ));
                    return;
                }
                self.pair_failed(format!(
                    "房主服务尚未就绪（HTTP {}），请稍候点击「重试配对」。",
                    r.code
                ));
            }
            PairStage::Login => {
                let local = self.forwards[0].0;
                let url = format!("http://localhost:{}/login", local);
                let r = self.http.post_form(
                    &url,
                    &[
                        ("_csrf", self.csrf.as_str()),
                        ("email", self.email.as_str()),
                        ("password", self.password.as_str()),
                    ],
                    Duration::from_secs(30),
                );
                if r.code == 0 {
                    self.pair_failed(
                        "无法连接房主服务：协作转发可能已中断。请确认房主仍在线、网络正常后重试。",
                    );
                    return;
                }
                if r.code == 200 && response_sets_sid(&r.set_cookies)
                    && serde_json::from_str::<Value>(&r.body).ok()
                        .is_some_and(|body| body["redir"] == "/project")
                {
                    if self.reuse_previous {
                        if let Err(e) = write_credential(&self.base_dir, &self.invite, &self.email, &self.password) {
                            self.pair_failed(format!("保存协作账号凭据失败：{}", e));
                            return;
                        }
                    }
                    self.complete_pair();
                    return;
                }
                if matches!(r.code, 200 | 401 | 403) && contains_suspended(&r.body) {
                    self.pair_failed(format!(
                        "协作账号 {} 登录失败（HTTP {}）：该账号已被房主停用。请联系房主在「账号中心」启用该账号后重试。",
                        self.email, r.code
                    ));
                    return;
                }
                if r.code != 401 {
                    self.pair_failed(login_service_error(r.code));
                    return;
                }
                self.retry_previous = true;
                self.pair_failed(format!(
                    "协作账号 {} 登录失败（HTTP {}）。若房主换过邀请码，请重试配对并确认旧账号。否则请向房主核实账号状态。",
                    self.email, r.code
                ));
            }
            PairStage::None => {}
        }
    }

    fn complete_pair(&mut self) {
        self.paired = true;
        self.set_phase(Phase::Ready);
        self.pair_stage = PairStage::None;
        self.pair_wait_ticks = 0;
        let email = self.email.clone();
        let password = self.password.clone();
        self.update(|m| {
            m.email = email;
            m.password = password;
            m.pair_info = "房主可在协作成员列表复制你的邮箱，在项目「分享」中邀请你。收到邀请后刷新项目列表并接受。".to_string();
            m.pair_kind = Kind::Normal;
            m.retry_visible = false;
            m.status = "协作账号已就绪，房主可在成员列表中复制你的邮箱。".to_string();
            m.status_kind = Kind::Success;
        });
        self.log(format!("协作账号配对完成：{}", self.email));
    }

    fn pair_failed(&mut self, reason: impl Into<String>) {
        let reason = reason.into();
        self.set_phase(Phase::Ready);
        self.pair_stage = PairStage::None;
        let email = self.email.clone();
        let password = self.password.clone();
        self.update(|m| {
            m.pair_info = format!("协作账号自动配对失败：{}", reason);
            m.pair_kind = Kind::Error;
            if !email.is_empty() && !password.is_empty() {
                m.email = email;
                m.password = password;
            }
            m.retry_visible = true;
            m.status = "已连接房主，可重试配对或在浏览器中登录。".to_string();
            m.status_kind = Kind::Error;
        });
        self.log(format!("协作账号配对失败：{}", reason));
    }

    fn fail(&mut self, reason: impl Into<String>) {
        let reason = reason.into();
        self.reset_pair_state();
        self.stop_network(false);
        self.set_phase(Phase::Error);
        self.update(|m| {
            m.status = format!("加入失败：{}", reason);
            m.status_kind = Kind::Error;
            m.open_port = None;
        });
        self.log(format!("加入失败：{}", reason));
    }

    fn stop_network(&mut self, log: bool) {
        if let Some(mut child) = self.core.take() {
            let _ = child.kill();
            let _ = child.wait();
            if log {
                self.log("网络组件已停止");
            }
        }
        if let Some(path) = self.config_path.take() {
            let _ = fs::remove_file(path);
        }
        self.rpc_port = 0;
        self.host_ipv4.clear();
        self.host_hostname.clear();
        self.forwards.clear();
        self.languages.clear();
        self.host_miss = 0;
        self.update(|m| {
            m.open_port = None;
            m.languages.clear();
            m.network.clear();
        });
    }

    fn reset_pair_state(&mut self) {
        self.grant = None;
        self.paired = false;
        self.pair_stage = PairStage::None;
        self.pair_wait_ticks = 0;
        self.csrf_attempts = 0;
        self.csrf.clear();
        self.email.clear();
        self.password.clear();
        self.need_register = false;
        self.reuse_previous = false;
        self.retry_previous = false;
        self.http.reset_session();
        self.update(|m| {
            m.pair_info.clear();
            m.pair_kind = Kind::Normal;
            m.email.clear();
            m.password.clear();
            m.retry_visible = false;
        });
    }

    fn reset_to_idle(&mut self) {
        self.stop_network(true);
        self.reset_pair_state();
        self.set_phase(Phase::Idle);
        self.update(|m| {
            m.status = "等待加入协作".to_string();
            m.status_kind = Kind::Normal;
            m.network.clear();
            m.languages.clear();
            m.open_port = None;
        });
    }

    fn core_exit_code(&mut self) -> Option<i32> {
        let child = self.core.as_mut()?;
        match child.try_wait() {
            Ok(Some(status)) => Some(status.code().unwrap_or(-1)),
            _ => None,
        }
    }

    // ---------- EasyTier ----------

    fn guest_toml(&self) -> String {
        let hostname = guest_hostname(&self.email);
        let network_name = format!("ayaka-collab-{}", &self.invite[0..8]);
        let network_secret = &self.invite[8..];

        let mut out = String::new();
        out.push_str(&format!("hostname = \"{}\"\n", hostname));
        out.push_str("dhcp = true\n");
        out.push_str("listeners = [\"tcp://0.0.0.0:0\", \"udp://0.0.0.0:0\"]\n");
        out.push_str("tcp_whitelist = [\"0\"]\n");
        out.push_str("udp_whitelist = []\n\n");
        out.push_str("[network_identity]\n");
        out.push_str(&format!("network_name = \"{}\"\n", network_name));
        out.push_str(&format!("network_secret = \"{}\"\n\n", network_secret));
        for node in BUILT_IN_NODES {
            out.push_str("[[peer]]\n");
            out.push_str(&format!("uri = \"{}\"\n\n", node));
        }
        out.push_str("[flags]\n");
        out.push_str("no_tun = true\n");
        out.push_str("latency_first = true\n");
        out.push_str("enable_kcp_proxy = true\n");
        out.push_str("enable_quic_proxy = true\n");
        out.push_str("data_compress_algo = 2\n");
        out.push_str("private_mode = true\n");
        out.push_str("p2p_only = false\n");
        out
    }

    fn run_cli(&self, args: &[&str]) -> CliResult {
        let mut command = Command::new(&self.cli_exe);
        command
            .arg("-p")
            .arg(format!("127.0.0.1:{}", self.rpc_port));
        for arg in args {
            command.arg(arg);
        }
        if let Some(dir) = self.cli_exe.parent() {
            command.current_dir(dir);
        }
        command.stdout(Stdio::piped()).stderr(Stdio::piped());
        #[cfg(windows)]
        {
            command.creation_flags(CREATE_NO_WINDOW);
        }

        let mut child = match command.spawn() {
            Ok(child) => child,
            Err(e) => {
                return CliResult {
                    ok: false,
                    output: String::new(),
                    error: e.to_string(),
                }
            }
        };

        match child.wait_timeout(Duration::from_secs(10)) {
            Ok(Some(status)) => match child.wait_with_output() {
                Ok(output) => CliResult {
                    ok: status.success(),
                    output: String::from_utf8_lossy(&output.stdout).into_owned(),
                    error: String::from_utf8_lossy(&output.stderr).trim().to_string(),
                },
                Err(e) => CliResult {
                    ok: false,
                    output: String::new(),
                    error: e.to_string(),
                },
            },
            Ok(None) => {
                let _ = child.kill();
                CliResult {
                    ok: false,
                    output: String::new(),
                    error: "CLI 超时".to_string(),
                }
            }
            Err(e) => {
                let _ = child.kill();
                CliResult {
                    ok: false,
                    output: String::new(),
                    error: e.to_string(),
                }
            }
        }
    }

    fn get_peers(&self) -> Option<Vec<Peer>> {
        let result = self.run_cli(&["-o", "json", "peer"]);
        if !result.ok {
            return None;
        }
        let value: Value = serde_json::from_str(result.output.trim()).ok()?;
        let items = match value {
            Value::Array(items) => items,
            Value::Object(_) => vec![value],
            _ => return None,
        };
        let mut peers = Vec::new();
        for item in items {
            let hostname = item
                .get("hostname")
                .and_then(Value::as_str)
                .unwrap_or("")
                .to_string();
            let ipv4 = item
                .get("ipv4")
                .and_then(Value::as_str)
                .unwrap_or("")
                .to_string();
            let cost = item
                .get("cost")
                .map(value_to_string)
                .unwrap_or_default();
            let lat_ms = item.get("lat_ms").and_then(value_to_f64);
            peers.push(Peer {
                hostname,
                ipv4,
                cost,
                lat_ms,
            });
        }
        Some(peers)
    }

    fn connected_node_count(&self) -> i32 {
        let result = self.run_cli(&["-o", "json", "connector"]);
        if !result.ok {
            return -1;
        }
        let value: Value = match serde_json::from_str(result.output.trim()) {
            Ok(value) => value,
            Err(_) => return -1,
        };
        let items = match value {
            Value::Array(items) => items,
            Value::Object(_) => vec![value],
            _ => return -1,
        };
        let mut count = 0;
        for item in items {
            let status = item
                .get("status")
                .map(value_to_string)
                .unwrap_or_default();
            if status == "0" {
                count += 1;
            }
        }
        count
    }
}

// ==================== HTTP（手动 Cookie 罐） ====================

struct HttpResponse {
    code: u16,
    body: String,
    set_cookies: Vec<String>,
    error: Option<String>,
}

// 只为当前已配对的语言端口签发一次跳转。会话只进响应头，不进 URL、日志或命令行。
struct BrowserGrant {
    listener: TcpListener,
    host: String,
    path: String,
    sid: String,
    target: u16,
    expires: Instant,
}

impl BrowserGrant {
    fn new(target: u16, sid: &str) -> std::io::Result<Self> {
        if sid.is_empty() || !sid.bytes().all(|c| c.is_ascii_graphic() && !b";,\"\\".contains(&c)) {
            return Err(std::io::ErrorKind::InvalidData.into());
        }
        let listener = TcpListener::bind(("127.0.0.1", 0))?;
        listener.set_nonblocking(true)?;
        Ok(Self {
            host: listener.local_addr()?.to_string(),
            listener,
            path: format!("/open/{}", random_hex(32)),
            sid: sid.to_owned(),
            target,
            expires: Instant::now() + Duration::from_secs(30),
        })
    }

    fn url(&self) -> String {
        format!("http://{}{}", self.host, self.path)
    }

    fn serve(&self) -> bool {
        if Instant::now() >= self.expires { return true; }
        let Ok((mut socket, _)) = self.listener.accept() else { return false };
        let timeout = Some(Duration::from_millis(600));
        if socket.set_nonblocking(false).is_err() || socket.set_read_timeout(timeout).is_err()
            || socket.set_write_timeout(timeout).is_err() { return false; }
        let mut buf = [0u8; 8192];
        let mut len = 0;
        let start = Instant::now();
        while len < buf.len() && start.elapsed() < Duration::from_secs(1) {
            let Ok(n) = socket.read(&mut buf[len..]) else { return false };
            if n == 0 { return false; }
            len += n;
            let Ok(text) = std::str::from_utf8(&buf[..len]) else { return false };
            let Some((head, _)) = text.split_once("\r\n\r\n") else { continue };
            let mut lines = head.lines();
            if lines.next() != Some(format!("GET {} HTTP/1.1", self.path).as_str())
                || !lines.any(|line| line.eq_ignore_ascii_case(&format!("Host: {}", self.host)))
                || Instant::now() >= self.expires { return false; }
            let response = format!(
                "HTTP/1.1 302 Found\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\n\
                 Set-Cookie: overleaf.sid={}; HttpOnly; Path=/; SameSite=Lax\r\n\
                 Location: http://127.0.0.1:{}/project\r\nContent-Length: 0\r\nConnection: close\r\n\r\n",
                self.sid, self.target);
            let _ = socket.write_all(response.as_bytes());
            return true;
        }
        false
    }
}

struct Http {
    cookies: HashMap<String, String>,
}

impl Http {
    fn new() -> Self {
        Self {
            cookies: HashMap::new(),
        }
    }

    fn reset_session(&mut self) {
        self.cookies.clear();
    }

    fn cookie_header(&self) -> String {
        self.cookies
            .iter()
            .map(|(k, v)| format!("{}={}", k, v))
            .collect::<Vec<_>>()
            .join("; ")
    }

    fn absorb_cookies(&mut self, set_cookies: &[String]) {
        for raw in set_cookies {
            let first = raw.split(';').next().unwrap_or("").trim();
            let Some(eq) = first.find('=') else { continue };
            let name = first[..eq].trim().to_string();
            let value = first[eq + 1..].trim().to_string();
            if name.is_empty() {
                continue;
            }
            let expired = raw.to_ascii_lowercase().contains("max-age=0");
            if value.is_empty() || expired {
                self.cookies.remove(&name);
            } else {
                self.cookies.insert(name, value);
            }
        }
    }

    fn request(
        &mut self,
        method: &str,
        url: &str,
        form: Option<&[(&str, &str)]>,
        timeout: Duration,
    ) -> HttpResponse {
        let agent = ureq::AgentBuilder::new().redirects(0).timeout(timeout).build();
        let mut request = agent.request(method, url);
        let cookies = self.cookie_header();
        if !cookies.is_empty() {
            request = request.set("Cookie", &cookies);
        }

        let result = match form {
            Some(fields) => request.set("Accept", "application/json").send_form(fields),
            None => request.call(),
        };

        let (code, response) = match result {
            Ok(response) => (response.status(), response),
            Err(ureq::Error::Status(code, response)) => (code, response),
            Err(error) => {
                return HttpResponse {
                    code: 0,
                    body: String::new(),
                    set_cookies: Vec::new(),
                    error: Some(error.to_string()),
                }
            }
        };

        let set_cookies: Vec<String> = response
            .all("set-cookie")
            .into_iter()
            .map(|value| value.to_string())
            .collect();
        let body = response.into_string().unwrap_or_default();
        self.absorb_cookies(&set_cookies);

        HttpResponse {
            code,
            body,
            set_cookies,
            error: None,
        }
    }

    fn get(&mut self, url: &str, timeout: Duration) -> HttpResponse {
        self.request("GET", url, None, timeout)
    }

    fn post_form(
        &mut self,
        url: &str,
        fields: &[(&str, &str)],
        timeout: Duration,
    ) -> HttpResponse {
        self.request("POST", url, Some(fields), timeout)
    }
}

// ==================== 契约辅助 ====================

#[derive(Serialize, Deserialize)]
struct CredentialFile {
    #[serde(rename = "Email")]
    email: String,
    #[serde(rename = "Password")]
    password: String,
}

pub fn find_invite(text: &str) -> Option<String> {
    if text.trim().is_empty() {
        return None;
    }
    let re = Regex::new(
        r"(?i)(?:A/)?([2-9A-HJKMNP-Z]{4})[-\s]*([2-9A-HJKMNP-Z]{4})[-\s]*([2-9A-HJKMNP-Z]{4})[-\s]*([2-9A-HJKMNP-Z]{4})",
    )
    .ok()?;
    let caps = re.captures(text)?;
    let mut digits = String::new();
    for i in 1..=4 {
        digits.push_str(caps.get(i)?.as_str());
    }
    let digits = digits.to_uppercase();
    if digits.chars().count() != 16 {
        return None;
    }
    let mut sum: u32 = 0;
    for (i, ch) in digits.chars().enumerate() {
        let index = ALPHABET.find(ch)? as u32;
        sum += index * (i as u32 + 1);
    }
    if sum % 31 != 0 {
        return None;
    }
    Some(digits)
}

// EasyTier 的主机名上限为 32 字节，只发布本地生成的协作邮箱。
fn guest_hostname(email: &str) -> String {
    let local = email.strip_suffix("@collab.ayaka.local").unwrap_or_default();
    if !Regex::new(r"^[a-z0-9._-]{1,32}\.[0-9a-f]{4}$").unwrap().is_match(local) {
        return format!("ayaka-guest-{}", random_hex(8));
    }
    if local.len() <= 28 {
        format!("ag1-{local}")
    } else {
        format!("ag2-{}-{}", &local[local.len() - 4..], &local[..23])
    }
}

fn sanitize_name(input: &str) -> String {
    let lower = input.trim().to_lowercase();
    let mut out = String::new();
    for ch in lower.chars() {
        if ch.is_ascii_lowercase() || ch.is_ascii_digit() || matches!(ch, '.' | '_' | '-') {
            out.push(ch);
        } else {
            out.push('_');
        }
    }
    let truncated: String = out.chars().take(32).collect();
    if truncated.is_empty() {
        "guest".to_string()
    } else {
        truncated
    }
}

fn random_hex(digits: usize) -> String {
    use rand::Rng;
    let mut rng = rand::thread_rng();
    let mut out = String::with_capacity(digits + 1);
    while out.len() < digits {
        out.push_str(&format!("{:02x}", rng.gen::<u8>()));
    }
    out.truncate(digits);
    out
}

fn generate_password() -> String {
    use rand::Rng;
    let mut rng = rand::thread_rng();
    let chars: Vec<char> = PASSWORD_CHARS.chars().collect();
    (0..24)
        .map(|_| chars[rng.gen_range(0..chars.len())])
        .collect()
}

fn get_or_create_guest_id(base_dir: &Path) -> (String, bool) {
    let path = base_dir.join("guest-id.txt");
    if let Ok(text) = fs::read_to_string(&path) {
        let value = text.trim().to_string();
        if is_hex4(&value) {
            return (value, false);
        }
    }
    let guest_id = random_hex(4);
    let temp = base_dir.join(format!("guest-id-{}.tmp", random_hex(16)));
    if crate::write_private(&temp, guest_id.as_bytes()).is_err() {
        return (guest_id, true);
    }
    if fs::rename(&temp, &path).is_err() {
        let _ = fs::remove_file(&temp);
        if let Ok(text) = fs::read_to_string(&path) {
            let value = text.trim().to_string();
            if is_hex4(&value) {
                return (value, false);
            }
        }
    }
    (guest_id, true)
}

fn is_hex4(value: &str) -> bool {
    value.len() == 4 && value.chars().all(|c| c.is_ascii_hexdigit() && !c.is_ascii_uppercase())
}

fn credential_path(base_dir: &Path, invite: &str) -> PathBuf {
    base_dir
        .join("collab-accounts")
        .join(format!("{}.json", invite))
}

fn read_credential(base_dir: &Path, invite: &str) -> Option<(String, String)> {
    let text = fs::read_to_string(credential_path(base_dir, invite)).ok()?;
    let cred: CredentialFile = serde_json::from_str(&text).ok()?;
    if cred.email.is_empty() || cred.password.is_empty() {
        return None;
    }
    let bytes = base64::engine::general_purpose::STANDARD
        .decode(cred.password)
        .ok()?;
    let plain = dpapi::unprotect(base_dir, &bytes).ok()?;
    let password = String::from_utf8(plain).ok()?;
    if password.is_empty() {
        return None;
    }
    Some((cred.email, password))
}

// The same address can belong to accounts on unrelated hosts. Never send a
// saved password to a new invitation without confirming the previous room.
fn previous_password(
    base: &Path, email: &str, excluded: &str, mut confirm: impl FnMut(&str, &str) -> bool,
) -> Option<String> {
    if !email.ends_with("@collab.ayaka.local") { return None; }
    let mut files: Vec<_> = fs::read_dir(base.join("collab-accounts")).ok()?.flatten().collect();
    files.sort_by_key(|f| std::cmp::Reverse(f.metadata().and_then(|m| m.modified()).ok()));
    let mut seen = std::collections::HashSet::new();
    for file in files {
        let path = file.path();
        if path.extension().and_then(|s| s.to_str()) != Some("json") { continue; }
        let Some(key) = path.file_stem().and_then(|s| s.to_str()) else { continue };
        if key.len() != 16 || find_invite(key).is_none() { continue; }
        let Some((saved, password)) = read_credential(base, key) else { continue };
        if saved.eq_ignore_ascii_case(email) && password != excluded && seen.insert(password.clone())
            && confirm(email, &key[..4]) {
            return Some(password);
        }
    }
    None
}

#[cfg(not(windows))]
fn confirm_previous_host(_: &str, _: &str) -> bool { false }

#[cfg(windows)]
fn confirm_previous_host(email: &str, prefix: &str) -> bool {
    use windows_sys::Win32::UI::WindowsAndMessaging::{
        MessageBoxW, IDYES, MB_YESNO, MB_ICONQUESTION, MB_DEFBUTTON2,
    };
    let message = format!("本机曾用 {email} 加入 A/{prefix}-… 。\n\n是同一房主换了邀请码吗？选“是”将使用原密码登录并保留项目权限。不同房主请选择“否”，以免向对方发送原密码。");
    let wide = |s: &str| s.encode_utf16().chain([0]).collect::<Vec<_>>();
    let text = wide(&message);
    let title = wide("确认协作房主");
    // Both buffers are NUL terminated and live until the modal call returns.
    unsafe { MessageBoxW(std::ptr::null_mut(), text.as_ptr(), title.as_ptr(),
                         MB_YESNO | MB_ICONQUESTION | MB_DEFBUTTON2) == IDYES }
}

fn write_credential(
    base_dir: &Path,
    invite: &str,
    email: &str,
    password: &str,
) -> std::io::Result<()> {
    let dir = base_dir.join("collab-accounts");
    fs::create_dir_all(&dir)?;
    let encrypted = dpapi::protect(base_dir, password.as_bytes())?;
    let encoded = base64::engine::general_purpose::STANDARD.encode(encrypted);
    let json = serde_json::to_string(&CredentialFile {
        email: email.to_string(),
        password: encoded,
    })
    .map_err(|e| std::io::Error::new(std::io::ErrorKind::Other, e))?;
    let path = credential_path(base_dir, invite);
    let temp = path.with_extension(format!("{}.tmp", random_hex(16)));
    crate::write_private(&temp, json.as_bytes())?;
    if let Err(error) = fs::rename(&temp, &path) {
        let _ = fs::remove_file(&temp);
        return Err(error);
    }
    Ok(())
}

fn parse_csrf(body: &str) -> Option<String> {
    let re = Regex::new(r#"ol-csrfToken" content="([^"]+)""#).ok()?;
    re.captures(body)
        .and_then(|caps| caps.get(1))
        .map(|m| m.as_str().to_string())
}

fn parse_lang(body: &str) -> Option<String> {
    let re = Regex::new(r#"<html[^>]*\blang\s*=\s*"([a-zA-Z\-]+)""#).ok()?;
    re.captures(body)
        .and_then(|caps| caps.get(1))
        .map(|m| m.as_str().to_string())
}

fn language_display(code: &str) -> String {
    match code.to_lowercase().as_str() {
        "en" | "en-us" | "en-gb" => "English",
        "zh-cn" => "简体中文",
        "zh-tw" => "繁體中文",
        "cs" => "Čeština",
        "da" => "Dansk",
        "fi" => "Suomi",
        "nl" => "Nederlands",
        "no" => "Norsk",
        "pl" => "Polski",
        "sv" => "Svenska",
        "tr" => "Türkçe",
        "ja" | "ja-jp" => "日本語",
        "fr" | "fr-fr" => "Français",
        "de" | "de-de" => "Deutsch",
        "ru" | "ru-ru" => "Русский",
        "es" | "es-es" => "Español",
        "pt" | "pt-br" => "Português",
        "ko" | "ko-kr" => "한국어",
        "it" | "it-it" => "Italiano",
        _ => return code.to_string(),
    }
    .to_string()
}

fn already_registered(body: &str) -> bool {
    let lower = body.to_lowercase();
    lower.contains("already")
        || body.contains("已被使用")
        || body.contains("已被注册")
        || body.contains("已经存在")
}

fn login_service_error(code: u16) -> String {
    if code == 429 {
        return "协作登录请求过于频繁（HTTP 429），请稍后重试配对。".into();
    }
    format!("未能建立协作登录会话（HTTP {code}），请检查房主服务后重试配对。")
}

fn contains_suspended(body: &str) -> bool {
    let lower = body.to_lowercase();
    lower.contains("suspend") || body.contains("停用") || body.contains("禁用")
}

fn response_sets_sid(set_cookies: &[String]) -> bool {
    for raw in set_cookies {
        for segment in raw.split(',') {
            let trimmed = segment.trim_start();
            if let Some((name, value)) = trimmed.split_once('=') {
                if !name.eq_ignore_ascii_case("overleaf.sid") { continue; }
                let value = value.split(';').next().unwrap_or("").trim();
                if !value.is_empty() {
                    return true;
                }
            }
        }
    }
    false
}

fn value_to_string(value: &Value) -> String {
    match value {
        Value::String(text) => text.clone(),
        Value::Number(number) => number.to_string(),
        Value::Bool(flag) => flag.to_string(),
        _ => String::new(),
    }
}

fn value_to_f64(value: &Value) -> Option<f64> {
    match value {
        Value::Number(number) => number.as_f64(),
        Value::String(text) => text.parse().ok(),
        _ => None,
    }
}

fn port_free(port: u16) -> bool {
    TcpListener::bind(("127.0.0.1", port)).is_ok()
}

fn free_port() -> u16 {
    TcpListener::bind("127.0.0.1:0")
        .and_then(|listener| listener.local_addr())
        .map(|addr| addr.port())
        .unwrap_or(0)
}

#[cfg(test)]
mod tests {
    use super::*;

    fn worker() -> BackendThread {
        let (_, rx) = mpsc::channel();
        BackendThread::new(PathBuf::new(), Arc::new(Mutex::new(Model::default())), rx)
    }

    #[test]
    fn service_errors_and_cookie_parsing() {
        assert!(login_service_error(429).contains("频繁"));
        assert!(login_service_error(503).contains("503"));
        assert!(!response_sets_sid(&["a=中文测试字符串".into()]));
        assert!(response_sets_sid(&["a=中文测试字符串, overleaf.sid=ok; Path=/".into()]));
    }

    #[test]
    fn changed_invite_requires_matching_address_and_confirmation() {
        let dir = std::env::temp_dir().join(format!("ayaka-test-{}", random_hex(12)));
        let email = "jane.d_oe.123a@collab.ayaka.local";
        let key = "2222222222222222";
        write_credential(&dir, key, email, "test-previous").unwrap();
        assert!(previous_password(&dir, "other.123a@collab.ayaka.local", "", |_, _| panic!()).is_none());
        assert!(previous_password(&dir, email, "test-previous", |_, _| panic!()).is_none());
        assert!(previous_password(&dir, email, "", |_, _| false).is_none());
        let old = previous_password(&dir, email, "", |addr, prefix| addr == email && prefix == "2222");
        assert_eq!(old.as_deref(), Some("test-previous"));
        fs::remove_file(credential_path(&dir, key)).unwrap();
        fs::remove_dir(dir.join("collab-accounts")).unwrap();
        #[cfg(unix)]
        fs::remove_file(dir.join("account.key")).unwrap();
        fs::remove_dir(dir).unwrap();
    }

    #[test]
    fn guest_hostname_fits_easytier_and_excludes_unrelated_addresses() {
        assert_eq!(guest_hostname("jane.d_oe.123a@collab.ayaka.local"), "ag1-jane.d_oe.123a");
        assert_eq!(guest_hostname("abcdefghijklmnopqrstuvw.123a@collab.ayaka.local").len(), 32);
        assert_eq!(guest_hostname("abcdefghijklmnopqrstuvwxyz.123a@collab.ayaka.local"),
                   "ag2-123a-abcdefghijklmnopqrstuvw");
        assert!(guest_hostname("jane.123a@example.com").starts_with("ayaka-guest-"));
    }

    #[test]
    fn browser_grant_is_local_and_only_serves_the_selected_port() {
        use std::net::TcpStream;
        assert!(BrowserGrant::new(8002, "bad\r\nvalue").is_err());
        let grant = BrowserGrant::new(8002, "mock-session").unwrap();
        assert!(!grant.url().contains("mock-session"));
        for path in ["/wrong", grant.path.as_str()] {
            let mut socket = TcpStream::connect(&grant.host).unwrap();
            write!(socket, "GET {path} HTTP/1.1\r\nHost: {}\r\n\r\n", grant.host).unwrap();
            let valid = path == grant.path;
            assert_eq!(grant.serve(), valid);
            let mut response = String::new();
            socket.read_to_string(&mut response).unwrap();
            assert_eq!(response.contains("overleaf.sid=mock-session; HttpOnly"), valid);
            assert_eq!(response.contains("http://127.0.0.1:8002/project"), valid);
        }
    }

    #[test]
    fn retry_resumes_pairing_without_losing_forwards() {
        let mut w = worker();
        w.forwards.push((61000, 8080));
        w.languages.push(("English".into(), 61000));
        w.enter_pair();
        w.pair_failed("test");
        w.handle(Cmd::RetryPair { name: "Jane".into() });
        assert_eq!(w.phase, Phase::Pair);
        assert!(matches!(w.pair_stage, PairStage::Prepare));
        assert_eq!(w.display_name, "Jane");
        assert_eq!(w.shared.lock().unwrap().open_port, Some(61000));
        assert!(!w.shared.lock().unwrap().retry_visible);
        w.handle(Cmd::Join { code: "".into(), name: "".into() });
        assert_eq!(w.phase, Phase::Pair);
        w.fail("test");
        let m = w.shared.lock().unwrap();
        assert!(m.open_port.is_none() && m.languages.is_empty() && m.password.is_empty());
    }
}
