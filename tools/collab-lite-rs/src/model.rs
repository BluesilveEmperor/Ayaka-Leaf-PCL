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
    pub address: String,
    pub languages: String,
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
            status: "未加入协作。请粘贴房主分享的邀请码后点击「加入协作」。".to_string(),
            status_kind: Kind::Normal,
            network: String::new(),
            address: String::new(),
            languages: String::new(),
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
    Disconnect,
    RetryPair,
}
