use chacha20poly1305::{aead::Aead, KeyInit, XChaCha20Poly1305, XNonce};
use rand::{rngs::OsRng, RngCore};
use std::{fs, io, os::unix::fs::PermissionsExt, path::Path};

fn cipher(dir: &Path, create: bool) -> io::Result<XChaCha20Poly1305> {
    let path = dir.join("account.key");
    if create && !path.exists() {
        let mut key = [0; 32];
        OsRng.fill_bytes(&mut key);
        let tmp = dir.join(format!("key-{:016x}", OsRng.next_u64()));
        crate::write_private(&tmp, &key)?;
        let result = fs::hard_link(&tmp, &path);
        let _ = fs::remove_file(tmp);
        match result {
            Err(e) if e.kind() != io::ErrorKind::AlreadyExists => return Err(e),
            _ => (),
        }
    }
    let meta = path.symlink_metadata()?;
    if !meta.is_file() || meta.permissions().mode() & 0o077 != 0 {
        return Err(io::ErrorKind::PermissionDenied.into());
    }
    XChaCha20Poly1305::new_from_slice(&fs::read(path)?)
        .map_err(|_| io::ErrorKind::InvalidData.into())
}
pub fn protect(dir: &Path, data: &[u8]) -> io::Result<Vec<u8>> {
    let mut nonce = [0; 24];
    OsRng.fill_bytes(&mut nonce);
    let encrypted = cipher(dir, true)?
        .encrypt(XNonce::from_slice(&nonce), data)
        .map_err(|_| io::ErrorKind::InvalidData)?;
    Ok([nonce.as_slice(), &encrypted].concat())
}
pub fn unprotect(dir: &Path, data: &[u8]) -> io::Result<Vec<u8>> {
    let (nonce, body) = data
        .split_at_checked(24)
        .ok_or(io::ErrorKind::InvalidData)?;
    cipher(dir, false)?
        .decrypt(XNonce::from_slice(nonce), body)
        .map_err(|_| io::ErrorKind::InvalidData.into())
}
