use std::io::{BufRead, BufReader};
use std::os::windows::process::CommandExt;
use std::process::{Command, Stdio};
use std::thread::{self, JoinHandle};

pub struct Update {
    pub label: String,
    pub installing: bool,
    target: Option<String>,
    worker: Option<JoinHandle<String>>,
}

impl Update {
    pub fn new() -> Self {
        let mut update = Self {
            label: String::new(),
            installing: false,
            target: None,
            worker: None,
        };
        update.start();
        update
    }

    pub fn start(&mut self) {
        if self.worker.is_some() {
            return;
        }
        let target = self.target.take();
        self.installing = target.is_some();
        self.label = if self.installing { "下载校验中…" } else { "检查更新中…" }.into();
        self.worker = Some(thread::spawn(move || {
            run(target).unwrap_or_else(|_| "ERROR".into())
        }));
    }

    pub fn poll(&mut self) -> bool {
        if !self.worker.as_ref().is_some_and(|job| job.is_finished()) {
            return false;
        }
        let line = self.worker.take().unwrap().join().unwrap_or_default();
        if self.installing && line.trim() == "READY" {
            return true;
        }
        self.installing = false;
        self.label = match line.trim() {
            "LATEST" => "已是最新".into(),
            "MISSING" => "暂无对应包".into(),
            s if s.starts_with("NEW ") => {
                let version = s[4..].to_owned();
                self.target = Some(version.clone());
                format!("更新至 {version}")
            }
            _ => "更新失败 · 重试".into(),
        };
        false
    }

    pub fn enabled(&self, idle: bool) -> bool {
        self.worker.is_none() && (idle || self.target.is_none())
    }

    pub fn hint(&self) -> String {
        let action = if self.target.is_some() {
            "断开协作后，点击下载、校验并重启"
        } else {
            "点击从 GitHub Releases 检查更新"
        };
        format!("当前版本 {}\n{action}", env!("CARGO_PKG_VERSION"))
    }
}

fn run(target: Option<String>) -> std::io::Result<String> {
    let helper = std::env::current_exe()?.with_file_name("Update-CollabLite.ps1");
    let win = std::env::var_os("SystemRoot").unwrap_or_else(|| r"C:\Windows".into());
    let mut cmd = Command::new(
        std::path::PathBuf::from(win).join(r"System32\WindowsPowerShell\v1.0\powershell.exe"),
    );
    cmd.args(["-NoProfile", "-NonInteractive", "-ExecutionPolicy", "Bypass", "-File"])
        .arg(helper)
        .args(["-Flavor", "Rust", "-Current", env!("CARGO_PKG_VERSION")]);
    if let Some(version) = target {
        cmd.arg("-Target").arg(version).arg("-ParentId").arg(std::process::id().to_string());
    }
    let mut child = cmd.creation_flags(0x08000000)
        .stdin(Stdio::null()).stdout(Stdio::piped()).stderr(Stdio::null()).spawn()?;
    let mut line = String::new();
    BufReader::new(child.stdout.take().unwrap()).read_line(&mut line)?;
    // READY means the verified files are staged. The helper waits for us to exit.
    if line.trim() != "READY" {
        child.wait()?;
    }
    Ok(line)
}
