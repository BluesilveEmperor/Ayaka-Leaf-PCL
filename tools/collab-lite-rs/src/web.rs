use collab_lite::{
    backend::Backend,
    model::{Cmd, Phase},
};
use serde::Deserialize;
use serde_json::json;
use std::{
    sync::{
        atomic::{AtomicBool, Ordering},
        mpsc,
    },
    time::Duration,
};
use tiny_http::{Header, Method, Request, Response, Server};

#[derive(Deserialize)]
#[serde(tag = "action", rename_all = "lowercase")]
enum Action {
    Status,
    Join { code: String, name: String },
    Open { port: u16 },
    Retry { name: String },
    Leave,
    Quit,
}

fn reply(req: Request, code: u16, mime: &str, body: String) {
    let mut response = Response::from_string(body).with_status_code(code);
    for (key,value) in [
        ("Content-Type",mime),
        ("Cache-Control","no-store"),
        ("Referrer-Policy","no-referrer"),
        ("X-Content-Type-Options","nosniff"),
        ("Content-Security-Policy","default-src 'none'; style-src 'unsafe-inline'; script-src 'unsafe-inline'; connect-src 'self'; frame-ancestors 'none'; base-uri 'none'; form-action 'none'"),
    ]{
        response.add_header(Header::from_bytes(key,value).unwrap());
    }
    let _ = req.respond(response);
}

fn header(req: &Request, key: &str) -> bool {
    req.headers()
        .iter()
        .filter(|h| h.field.equiv("X-Ayaka"))
        .map(|h| h.value.as_str())
        .eq([key])
}

pub fn serve(backend: &Backend, stop: &AtomicBool) -> Result<(), String> {
    let server = Server::http("127.0.0.1:0").map_err(|e| e.to_string())?;
    let host = server.server_addr().to_string();
    let token = format!("{:032x}", rand::random::<u128>());
    let url = format!("http://{host}/#{token}");
    println!("本机协作界面（含临时控制密钥，请勿转发）\n{url}\n按 Ctrl+C 关闭。");
    #[cfg(not(target_env = "ohos"))]
    if std::env::var_os("AYAKA_NO_BROWSER").is_none() {
        let _ = collab_lite::open_url(&url);
    }
    let shared = backend.shared();
    while !stop.load(Ordering::Relaxed) {
        if backend.finished() {
            return Err("协作进程已退出".into());
        }
        let Some(mut req) = server
            .recv_timeout(Duration::from_millis(200))
            .map_err(|e| e.to_string())?
        else {
            continue;
        };
        let valid_host = req
            .headers()
            .iter()
            .filter(|h| h.field.equiv("Host"))
            .map(|h| h.value.as_str())
            .eq([host.as_str()]);
        if valid_host && req.method() == &Method::Get && req.url() == "/" {
            reply(
                req,
                200,
                "text/html; charset=utf-8",
                include_str!("ui.html").into(),
            );
            continue;
        }
        if !valid_host
            || req.method() != &Method::Post
            || req.url() != "/api"
            || !header(&req, &token)
            || !matches!(req.body_length(), Some(1..=4096))
        {
            reply(req, 403, "text/plain", "拒绝访问".into());
            continue;
        }
        let Ok(action) = serde_json::from_reader::<_, Action>(req.as_reader()) else {
            reply(req, 400, "text/plain", "请求格式无效".into());
            continue;
        };
        let m = shared.lock().unwrap().clone();
        let mut grant = None;
        match action {
            Action::Join { code, name } => backend.send(Cmd::Join { code, name }),
            Action::Retry { name } if m.retry_visible => backend.send(Cmd::RetryPair { name }),
            Action::Open { port }
                if m.phase == Phase::Ready && m.languages.iter().any(|(_, p)| *p == port) =>
            {
                let (tx, rx) = mpsc::channel();
                backend.send(Cmd::Grant(port, tx));
                grant = rx.recv_timeout(Duration::from_secs(3)).ok();
            }
            Action::Leave => backend.send(Cmd::Disconnect),
            Action::Quit => stop.store(true, Ordering::Relaxed),
            Action::Status => (),
            _ => {
                reply(req, 409, "text/plain", "当前状态无法执行此操作".into());
                continue;
            }
        }
        let body = json!({"phase":format!("{:?}",m.phase),"status":m.status,"network":m.network,
            "email":m.email,"info":m.pair_info,"languages":m.languages,"retry":m.retry_visible,"grant":grant});
        reply(req, 200, "application/json", body.to_string());
    }
    Ok(())
}
