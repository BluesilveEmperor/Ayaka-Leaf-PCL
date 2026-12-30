param(
    [ValidateSet('x64', 'arm64')]
    [string]$Platform = 'x64'
)

# 构建 Ayaka 协作轻量端（Rust 版）
# 用法：pwsh build.ps1 [-Platform x64|arm64]
# 产物：target\release\collab-lite.exe

$ErrorActionPreference = 'Stop'

$cargo = Join-Path $env:USERPROFILE '.cargo\bin\cargo.exe'
if (-not (Test-Path -LiteralPath $cargo)) { $cargo = 'cargo' }

$toolchain = if ($Platform -eq 'x64') {
    'stable-x86_64-pc-windows-msvc'
} else {
    'stable-aarch64-pc-windows-msvc'
}

Push-Location $PSScriptRoot
try {
    & $cargo "+$toolchain" build --release
    if ($LASTEXITCODE -ne 0) { throw "cargo build 失败（$LASTEXITCODE）" }
    $exe = Join-Path $PSScriptRoot 'target\release\collab-lite.exe'
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot '../collab-lite/Update-CollabLite.ps1') -Destination (Split-Path -Parent $exe) -Force

    # 复制 EasyTier 组件到产物目录（优先本地 tools\collab-lite\easytier，其次构建缓存）
    $arch = if ($Platform -eq 'x64') { 'x86_64' } else { 'arm64' }
    $targetEasyDir = Join-Path $PSScriptRoot 'target\release\easytier'
    $sources = @(
        (Join-Path $PSScriptRoot "..\collab-lite\easytier")
        (Join-Path ([System.IO.Path]::GetTempPath()) "ayaka-collab-lite-cache\$arch")
    )
    $copied = $false
    foreach ($source in $sources) {
        if (Test-Path -LiteralPath (Join-Path $source 'easytier-core.exe')) {
            New-Item -ItemType Directory -Path $targetEasyDir -Force | Out-Null
            Copy-Item -Path (Join-Path $source '*') -Destination $targetEasyDir -Force
            $copied = $true
            Write-Host ("已复制 EasyTier 组件：{0}" -f $source)
            break
        }
    }
    if (-not $copied) {
        Write-Warning "未找到 EasyTier 组件；请先运行 tools\collab-lite\build-collab-lite.ps1 下载缓存后再构建。"
    }

    Write-Host ("构建完成：{0}" -f $exe)
} finally {
    Pop-Location
}
