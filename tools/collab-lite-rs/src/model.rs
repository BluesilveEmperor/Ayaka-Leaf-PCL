use std::sync::{Arc, Mutex};

/// 协作状态机阶段（与 PowerShell 版一致）。
#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Phase {
    Idle,
    WaitCore,
    FindHost,
    Forward,
    Probe,
    Pair,
    Ready,
    Error,
}

#[derive(Clone, Copy, PartialEq, Eq, Debug)]
pub enum Kind {
    Normal,
    Success,
    Error,
}

/// 界面只读快照；后台线程通过 `<Shared>` 更新。
#[derive(Clone)]
pub struct Model {
    pub phase: Phase,
    pub status: String,
    pub status_kind: Kind,
    pub network: String,
    pub languages: Vec<(String, u16)>,
    pub pair_info: String,
    pub pair_kind: Kind,
    pub email: String,
    pub password: String,
    pub retry_visible: bool,
    pub open_port: Option<u16>,
    pub logs: Vec<String>,
}

impl Default for Model {
    fn default() -> Self {
        Self {
            phase: Phase::Idle,
            status: "等待加入协作".to_string(),
            status_kind: Kind::Normal,
            network: String::new(),
            languages: Vec::new(),
            pair_info: String::new(),
            pair_kind: Kind::Normal,
            email: String::new(),
            password: String::new(),
            retry_visible: false,
            open_port: None,
            logs: Vec::new(),
        }
    }
}

pub type Shared = Arc<Mutex<Model>>;

/// 界面 → 后台命令。
pub enum Cmd {
    Join { code: String, name: String },
    Open(u16),
    /// 将一次性本机跳转地址交给本地 UI，避免启动外部浏览器。
    Grant(u16, std::sync::mpsc::Sender<String>),
    Disconnect,
    RetryPair { name: String },
}
