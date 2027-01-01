mod web;
use collab_lite::{
    backend::{find_invite, Backend},
    model::{Cmd, Phase},
};
use std::{
    io::{self, IsTerminal},
    process::ExitCode,
    sync::{
        atomic::{AtomicBool, Ordering},
        mpsc, Arc,
    },
    time::Duration,
};

const HELP: &str = "Ayaka 协作轻量端
  ayaka join [--name 显示名] [--lang 语言] [--open] [--stdin]
  ayaka ui                  本机图形界面
  ayaka doctor              检查网络组件和数据目录
  ayaka --version
默认隐藏输入邀请码，--stdin 从标准输入读取一行。连接后保持运行，Ctrl+C 退出。
交互命令：status、open [语言]、retry、quit。仅在本机受信终端使用。";

fn main() -> ExitCode {
    match run() {
        Ok(()) => ExitCode::SUCCESS,
        Err(e) => {
            eprintln!("Ayaka · {e}");
            ExitCode::FAILURE
        }
    }
}

fn run() -> Result<(), String> {
    let mut args = std::env::args().skip(1);
    let mode = args.next().unwrap_or_else(|| "--help".into());
    match mode.as_str() {
        "--help" | "-h" | "help" => {
            println!("{HELP}");
            return Ok(());
        }
        "--version" | "-V" => {
            println!("ayaka {}", env!("CARGO_PKG_VERSION"));
            return Ok(());
        }
        "join" | "doctor" | "ui" => (),
        _ => return Err(HELP.into()),
    }
    let mut name = String::new();
    let mut lang = String::new();
    let mut open = false;
    let mut pipe = false;
    while let Some(arg) = args.next() {
        match arg.as_str() {
            "--name" if mode == "join" => name = args.next().ok_or("缺少显示名")?,
            "--lang" if mode == "join" => lang = args.next().ok_or("缺少语言")?,
            "--open" if mode == "join" => open = true,
            "--stdin" if mode == "join" => pipe = true,
            _ => return Err(HELP.into()),
        }
    }
    let dir = collab_lite::data_dir().map_err(|e| e.to_string())?;
    if mode == "doctor" {
        println!("数据目录 {}", dir.display());
        for tool in ["easytier-core", "easytier-cli"] {
            let path = collab_lite::component_dir()
                .join(format!("{tool}{}", std::env::consts::EXE_SUFFIX));
            let out = std::process::Command::new(&path)
                .arg("--version")
                .output()
                .map_err(|e| format!("{} · {e}", path.display()))?;
            if !out.status.success() {
                return Err(format!("{tool} 版本检查失败"));
            }
            println!("{}", String::from_utf8_lossy(&out.stdout).trim());
        }
        return Ok(());
    }
    let mut backend = Backend::start(dir);
    let stop = Arc::new(AtomicBool::new(false));
    let signal = stop.clone();
    if mode == "ui" {
        ctrlc::set_handler(move || signal.store(true, Ordering::Relaxed))
            .map_err(|e| e.to_string())?;
        return web::serve(&backend, &stop);
    }
    let interactive = io::stdin().is_terminal() && !pipe;
    let code = if pipe {
        let mut line = String::new();
        io::stdin()
            .read_line(&mut line)
            .map_err(|e| e.to_string())?;
        line
    } else {
        rpassword::prompt_password("房主邀请码：").map_err(|e| e.to_string())?
    };
    if find_invite(&code).is_none() {
        return Err("邀请码校验失败".into());
    }
    ctrlc::set_handler(move || signal.store(true, Ordering::Relaxed)).map_err(|e| e.to_string())?;
    let (tx, rx) = mpsc::channel();
    if interactive {
        std::thread::spawn(move || {
            for line in io::stdin().lines().map_while(Result::ok) {
                if tx.send(line).is_err() {
                    return;
                }
            }
            let _ = tx.send("quit".into());
        });
    }
    backend.send(Cmd::Join {
        code,
        name: name.clone(),
    });
    let shared = backend.shared();
    let mut last = None;
    while !stop.load(Ordering::Relaxed) {
        if backend.finished() {
            return Err("协作进程已退出".into());
        }
        let m = shared.lock().unwrap().clone();
        let state = (
            m.phase,
            m.status.clone(),
            m.pair_info.clone(),
            m.network.clone(),
        );
        let mut cmd = rx.try_recv().unwrap_or_default();
        if m.phase == Phase::Error {
            return Err(m.status);
        }
        if last.as_ref() != Some(&state) || cmd == "status" {
            println!("{} {}", m.status, m.network);
            if m.phase == Phase::Ready {
                println!("{} {}", m.email, m.pair_info);
                for (i, (label, port)) in m.languages.iter().enumerate() {
                    println!("{} · {label}  http://127.0.0.1:{port}/project", i + 1);
                }
                if open && !matches!(cmd.trim(), "quit" | "exit") {
                    if select_port(&m.languages, &lang).is_none() {
                        return Err("所选语言不可用".into());
                    }
                    cmd = format!("open {lang}");
                    open = false
                }
                if interactive {
                    println!("open [序号或语言] · retry · status · quit");
                }
            }
            last = Some(state);
        }
        match cmd.trim() {
            "quit" | "exit" => break,
            "retry" if m.retry_visible => backend.send(Cmd::RetryPair { name: name.clone() }),
            "" | "status" => (),
            input if input == "open" || input.starts_with("open ") => {
                let value = input[4..].trim();
                if let Some(port) = select_port(&m.languages, value) {
                    backend.send(Cmd::Open(port));
                } else {
                    eprintln!("请在连接就绪后选择已列出的语言或序号。")
                }
            }
            _ => eprintln!("可用命令：status、open [语言]、retry、quit"),
        }
        std::thread::sleep(Duration::from_millis(150));
    }
    backend.stop();
    Ok(())
}

fn select_port(list: &[(String, u16)], value: &str) -> Option<u16> {
    if value.is_empty() {
        return list.first().map(|x| x.1);
    }
    list.iter()
        .enumerate()
        .find(|(i, (label, _))| value == (i + 1).to_string() || value.eq_ignore_ascii_case(label))
        .map(|(_, x)| x.1)
}

#[test]
fn language_choice_is_limited_to_probed_ports() {
    let langs = vec![("中文".into(), 3000), ("English".into(), 3001)];
    assert_eq!(select_port(&langs, ""), Some(3000));
    assert_eq!(select_port(&langs, "english"), Some(3001));
    assert_eq!(select_port(&langs, "2"), Some(3001));
    assert_eq!(select_port(&langs, "3002"), None);
}
