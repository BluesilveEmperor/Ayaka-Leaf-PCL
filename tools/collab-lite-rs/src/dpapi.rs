//! Windows DPAPI（CurrentUser）封装，与主程序 / PowerShell 版同一保护方式。

use windows_sys::Win32::Foundation::LocalFree;
use windows_sys::Win32::Security::Cryptography::{
    CryptProtectData, CryptUnprotectData, CRYPT_INTEGER_BLOB,
};

/// CRYPTPROTECT_UI_FORBIDDEN
const UI_FORBIDDEN: u32 = 1;

pub fn protect(_: &std::path::Path, data: &[u8]) -> std::io::Result<Vec<u8>> {
    crypt(data, true)
}

pub fn unprotect(_: &std::path::Path, data: &[u8]) -> std::io::Result<Vec<u8>> {
    crypt(data, false)
}

fn crypt(data: &[u8], encrypt: bool) -> std::io::Result<Vec<u8>> {
    unsafe {
        let mut input = CRYPT_INTEGER_BLOB {
            cbData: data.len() as u32,
            pbData: data.as_ptr() as *mut u8,
        };
        let mut output = CRYPT_INTEGER_BLOB {
            cbData: 0,
            pbData: std::ptr::null_mut(),
        };

        let ok = if encrypt {
            CryptProtectData(
                &mut input,
                std::ptr::null(),
                std::ptr::null(),
                std::ptr::null(),
                std::ptr::null(),
                UI_FORBIDDEN,
                &mut output,
            )
        } else {
            CryptUnprotectData(
                &mut input,
                std::ptr::null_mut(),
                std::ptr::null(),
                std::ptr::null(),
                std::ptr::null(),
                UI_FORBIDDEN,
                &mut output,
            )
        };

        if ok == 0 {
            return Err(std::io::Error::last_os_error());
        }

        let slice = std::slice::from_raw_parts(output.pbData, output.cbData as usize);
        let result = slice.to_vec();
        LocalFree(output.pbData as *mut core::ffi::c_void);
        Ok(result)
    }
}
