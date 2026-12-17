# AyakaLauncher 本地 https 证书（CA）独立安装脚本
# 用法：
#   Install-AyakaCA.bat                    安装到当前用户（无需管理员）
#   Install-AyakaCA.bat -AllUsers          安装到本机所有用户（自动请求管理员）
#   Install-AyakaCA.bat -Uninstall         从当前用户卸载
#   Install-AyakaCA.bat -Uninstall -AllUsers  从本机所有用户卸载（自动请求管理员）
[CmdletBinding()]
param(
    [switch]$AllUsers,
    [switch]$Uninstall
)

$ErrorActionPreference = 'Stop'
try { [Console]::OutputEncoding = [System.Text.Encoding]::UTF8 } catch { }

$certPath = Join-Path $PSScriptRoot 'ayaka-ca.crt'
if (-not (Test-Path -LiteralPath $certPath)) {
    Write-Host "[错误] 未找到证书文件：$certPath" -ForegroundColor Red
    exit 1
}

# -AllUsers 需要管理员：非管理员时以管理员身份重启自身
if ($AllUsers) {
    $identity = [Security.Principal.WindowsIdentity]::GetCurrent()
    $principal = New-Object Security.Principal.WindowsPrincipal($identity)
    if (-not $principal.IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)) {
        Write-Host '需要管理员权限，正在请求提升…'
        $escapedPath = $PSCommandPath.Replace("'", "''")
        $inner = "& '$escapedPath' -AllUsers"
        if ($Uninstall) { $inner += ' -Uninstall' }
        $inner += "; Read-Host '按回车键关闭'"
        try {
            $p = Start-Process -FilePath 'powershell.exe' `
                -ArgumentList @('-NoProfile', '-ExecutionPolicy', 'Bypass', '-Command', "`"$inner`"") `
                -Verb RunAs -Wait -PassThru
            exit $p.ExitCode
        } catch {
            Write-Host '[错误] 未获得管理员权限，已取消。' -ForegroundColor Red
            exit 1
        }
    }
}

$storeLoc = if ($AllUsers) {
    [System.Security.Cryptography.X509Certificates.StoreLocation]::LocalMachine
} else {
    [System.Security.Cryptography.X509Certificates.StoreLocation]::CurrentUser
}
$storeName = [System.Security.Cryptography.X509Certificates.StoreName]::Root
$scopeText = if ($AllUsers) { '本机所有用户（LocalMachine）' } else { '当前用户（CurrentUser）' }

try {
    $cert = New-Object System.Security.Cryptography.X509Certificates.X509Certificate2($certPath)
} catch {
    Write-Host "[错误] 无法读取证书文件：$($_.Exception.Message)" -ForegroundColor Red
    exit 1
}

Write-Host '================================================'
Write-Host '  AyakaLauncher 本地 https 证书（CA）安装程序'
Write-Host '================================================'
Write-Host "证书主体：$($cert.Subject)"
Write-Host "证书指纹：$($cert.Thumbprint)"
Write-Host "有效期至：$($cert.NotAfter.ToString('yyyy-MM-dd'))"
Write-Host "目标存储：受信任的根证书颁发机构 -> $scopeText"
Write-Host ''

$store = New-Object System.Security.Cryptography.X509Certificates.X509Store($storeName, $storeLoc)
try {
    $store.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadWrite)
    $existing = @($store.Certificates | Where-Object { $_.Thumbprint -eq $cert.Thumbprint })
    if ($Uninstall) {
        if ($existing.Count -eq 0) {
            Write-Host '未在该存储区找到该证书，无需卸载。'
        } else {
            foreach ($c in $existing) { $store.Remove($c) }
            Write-Host '已卸载：证书已从受信任的根证书颁发机构移除。' -ForegroundColor Green
        }
    } else {
        if ($existing.Count -gt 0) {
            Write-Host '该证书已安装（指纹一致），无需重复安装。' -ForegroundColor Green
        } else {
            $store.Add($cert)
            Write-Host '安装成功：已加入受信任的根证书颁发机构。' -ForegroundColor Green
            Write-Host '之后访问 https://localhost:<https端口> 将不再提示证书不受信任。'
        }
    }
} catch {
    Write-Host "[错误] 操作证书存储失败：$($_.Exception.Message)" -ForegroundColor Red
    exit 1
} finally {
    $store.Close()
}

# 回读校验
$verify = New-Object System.Security.Cryptography.X509Certificates.X509Store($storeName, $storeLoc)
$verify.Open([System.Security.Cryptography.X509Certificates.OpenFlags]::ReadOnly)
$present = @($verify.Certificates | Where-Object { $_.Thumbprint -eq $cert.Thumbprint }).Count -gt 0
$verify.Close()

if ($Uninstall) {
    if ($present) {
        Write-Host '[错误] 卸载校验失败：证书仍在存储区中。' -ForegroundColor Red
        exit 1
    }
    Write-Host '校验通过：证书已不存在。'
} else {
    if (-not $present) {
        Write-Host '[错误] 安装校验失败：回读未找到证书。' -ForegroundColor Red
        exit 1
    }
    Write-Host '校验通过：证书已在受信任的根证书颁发机构中。'
}
exit 0
