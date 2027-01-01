pub mod backend;
#[cfg(windows)]
mod dpapi;
#[cfg(unix)]
#[path = "unix_credentials.rs"]
mod dpapi;
pub mod model;

use std::{
    env, fs,
    io::{self, Write},
    path::{Path, PathBuf},
    process::Command,
};

fn executable_dir() -> io::Result<PathBuf> {
    Ok(env::current_exe()?
        .parent()
        .ok_or(io::ErrorKind::NotFound)?
        .to_owned())
}

pub fn component_dir() -> PathBuf {
    env::var_os("AYAKA_EASYTIER_DIR")
        .map(PathBuf::from)
        .or_else(|| executable_dir().ok().map(|dir| dir.join("easytier")))
        .unwrap_or_else(|| PathBuf::from("easytier"))
}

pub fn data_dir() -> io::Result<PathBuf> {
    let dir = if let Some(path) = env::var_os("AYAKA_DATA_DIR") {
        PathBuf::from(path)
    } else {
        #[cfg(windows)]
        {
            executable_dir()?
        }
        #[cfg(unix)]
        {
            let home = env::var_os("HOME")
                .map(PathBuf::from)
                .ok_or(io::ErrorKind::NotFound)?;
            #[cfg(target_os = "macos")]
            let root = home.join("Library/Application Support");
            #[cfg(not(target_os = "macos"))]
            let root = env::var_os("XDG_DATA_HOME")
                .map(PathBuf::from)
                .unwrap_or_else(|| home.join(".local/share"));
            root.join("ayaka-collab")
        }
    };
    #[cfg(unix)]
    {
        use std::os::unix::fs::{DirBuilderExt, PermissionsExt};
        fs::DirBuilder::new()
            .recursive(true)
            .mode(0o700)
            .create(&dir)?;
        let meta = dir.symlink_metadata()?;
        if !meta.is_dir() || meta.permissions().mode() & 0o077 != 0 {
            return Err(io::Error::new(
                io::ErrorKind::PermissionDenied,
                "请使用独立的私有目录（权限 700）",
            ));
        }
    }
    #[cfg(windows)]
    fs::create_dir_all(&dir)?;
    dir.canonicalize()
}

fn write_private(path: &Path, data: &[u8]) -> io::Result<()> {
    let mut options = fs::OpenOptions::new();
    options.write(true).create_new(true);
    #[cfg(unix)]
    {
        use std::os::unix::fs::OpenOptionsExt;
        options.mode(0o600);
    }
    let mut file = options.open(path)?;
    if let Err(e) = file.write_all(data) {
        drop(file);
        let _ = fs::remove_file(path);
        return Err(e);
    }
    Ok(())
}

pub fn open_url(url: &str) -> io::Result<()> {
    let rest = url
        .strip_prefix("http://127.0.0.1:")
        .ok_or(io::ErrorKind::InvalidInput)?;
    if !rest.bytes().all(|b| b.is_ascii_alphanumeric() || matches!(b, b'/' | b'#')) {
        return Err(io::ErrorKind::InvalidInput.into());
    }
    #[cfg(windows)]
    let mut cmd = {
        use std::os::windows::process::CommandExt;
        let mut cmd = Command::new("cmd");
        cmd.args(["/D", "/C", "start", ""])
            .creation_flags(0x08000000);
        cmd
    };
    #[cfg(target_os = "macos")]
    let mut cmd = Command::new("/usr/bin/open");
    #[cfg(all(unix, not(target_os = "macos")))]
    let mut cmd = Command::new("xdg-open");
    let mut child = cmd.arg(url).spawn()?;
    std::thread::spawn(move || {
        let _ = child.wait();
    });
    Ok(())
}
