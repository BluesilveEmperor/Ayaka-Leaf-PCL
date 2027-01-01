param(
    [ValidateSet('x64', 'arm64')]
    [string]$Platform = 'x64',
    [string]$Version = '',
    [string]$OutDir = ''
)

# 打包 Rust 版协作轻量端（含 EasyTier 组件）为 Release 附件
# 用法：pwsh package.ps1 [-Platform x64|arm64] [-Version X.Y.Z] [-OutDir <目录>]
# 产物：release\AyakaCollabLite-Rust_<版本>_<平台>.zip + .sha256

$ErrorActionPreference = 'Stop'

$root = $PSScriptRoot
$repoRoot = Split-Path -Parent (Split-Path -Parent $root)
if (-not $OutDir) { $OutDir = Join-Path $repoRoot 'release' }
$manifest = Get-Content (Join-Path $root 'Cargo.toml') -Raw
if ($manifest -notmatch '(?m)^version\s*=\s*"([^"]+)"') { throw '无法读取轻量端版本号' }
if ($Version -and $Version -ne $Matches[1]) { throw '安装包版本必须与 Cargo.toml 一致' }
$Version = $Matches[1]

# ---- EasyTier 版本与哈希（与主程序 EasyTierPackage.cs 完全一致） ----
$EasyTierVersion = '2.6.4'
$EasyTierFiles = @('easytier-core.exe', 'easytier-cli.exe', 'Packet.dll')
$EasyTierHashes = @{
    'x86_64' = @{
        'easytier-core.exe' = 'da7eb2d24b5416f3d3407636949e964a0750e3f9dc53a828cb6799a57ead445d'
        'easytier-cli.exe'  = 'd8783e851e944b44a9b71b39fd02f227ec0a2a82b3165c55ead5dd32dcde53a1'
        'Packet.dll'        = 'c7c03a87eac7243ccbe331554624b18803010b740e311fc8cfddb573096eacac'
    }
    'arm64'   = @{
        'easytier-core.exe' = 'da912e2befd4c59c81228c0dac7e19f0190aa4221475117108ad2f0045b3065d'
        'easytier-cli.exe'  = '295852b6d68ab5c675437f19f37e975e90d41814ec76eabc135d3eb367bfccd0'
        'Packet.dll'        = 'fe56bf638c1f05751a4f36377d71f48fb7f43446e92475eda32dc0f4f2ebd60c'
    }
}

$arch = if ($Platform -eq 'x64') { 'x86_64' } else { 'arm64' }
$targetTriple = if ($Platform -eq 'x64') { 'x86_64-pc-windows-msvc' } else { 'aarch64-pc-windows-msvc' }
$hostToolchain = 'stable-x86_64-pc-windows-msvc'
$cargo = Join-Path $env:USERPROFILE '.cargo\bin\cargo.exe'
if (-not (Test-Path -LiteralPath $cargo)) { $cargo = 'cargo' }

function Get-Sha256([string]$Path) {
    return (Get-FileHash -LiteralPath $Path -Algorithm SHA256).Hash.ToLowerInvariant()
}

# ---- 1. 构建 ----
Push-Location $root
try {
    if ($Platform -ne 'x64') {
        $rustup = Join-Path $env:USERPROFILE '.cargo\bin\rustup.exe'
        if (Test-Path -LiteralPath $rustup) {
            & $rustup target add $targetTriple --toolchain $hostToolchain | Out-Null
            if ($LASTEXITCODE -ne 0) { throw "rustup target add $targetTriple 失败" }
        }
        & $cargo "+$hostToolchain" build --release --locked --target $targetTriple
    } else {
        & $cargo "+$hostToolchain" build --release --locked
    }
    if ($LASTEXITCODE -ne 0) { throw "cargo build 失败（$LASTEXITCODE）" }
} finally {
    Pop-Location
}

$exePath = if ($Platform -eq 'x64') {
    Join-Path $root 'target\release\collab-lite.exe'
} else {
    Join-Path $root "target\$targetTriple\release\collab-lite.exe"
}
if (-not (Test-Path -LiteralPath $exePath)) { throw "未找到构建产物：$exePath" }

# ---- 2. 准备 EasyTier 组件（缓存命中则校验复用，否则下载） ----
$cacheDir = Join-Path ([System.IO.Path]::GetTempPath()) 'ayaka-collab-lite-cache'
$archCache = Join-Path $cacheDir $arch
$needDownload = $false
foreach ($file in $EasyTierFiles) {
    $cached = Join-Path $archCache $file
    if (-not (Test-Path -LiteralPath $cached) -or (Get-Sha256 $cached) -ne $EasyTierHashes[$arch][$file]) {
        $needDownload = $true
    }
}

if ($needDownload) {
    $asset = "easytier-windows-$arch-v$EasyTierVersion.zip"
    $sources = @(
        "https://gitee.com/easytier/EasyTier/releases/download/v$EasyTierVersion/$asset"
        "https://github.com/EasyTier/EasyTier/releases/download/v$EasyTierVersion/$asset"
        "https://ghfast.top/https://github.com/EasyTier/EasyTier/releases/download/v$EasyTierVersion/$asset"
        "https://gh-proxy.com/https://github.com/EasyTier/EasyTier/releases/download/v$EasyTierVersion/$asset"
    )
    $archivePath = Join-Path $cacheDir $asset
    New-Item -ItemType Directory -Path $cacheDir -Force | Out-Null

    $ok = $false
    $lastError = $null
    foreach ($url in $sources) {
        try {
            Write-Host "下载 $url …"
            Invoke-WebRequest -Uri $url -OutFile $archivePath -UseBasicParsing -TimeoutSec 300
            $ok = $true
            break
        } catch {
            $lastError = $_
            Write-Host "  下载失败：$($_.Exception.Message)"
        }
    }
    if (-not $ok) { throw "EasyTier 组件下载失败（所有源均不可用）：$($lastError.Exception.Message)" }

    Add-Type -AssemblyName System.IO.Compression.FileSystem | Out-Null
    New-Item -ItemType Directory -Path $archCache -Force | Out-Null
    $zip = [System.IO.Compression.ZipFile]::OpenRead($archivePath)
    try {
        foreach ($file in $EasyTierFiles) {
            $entry = $null
            foreach ($e in $zip.Entries) {
                $name = $e.FullName.Replace('\', '/')
                if ($name -eq $file -or $name.EndsWith('/' + $file)) { $entry = $e; break }
            }
            if ($null -eq $entry) { throw "EasyTier 压缩包中缺少 $file" }
            $temp = Join-Path $archCache ($file + '.tmp')
            [System.IO.Compression.ZipFileExtensions]::ExtractToFile($entry, $temp, $true)
            $hash = Get-Sha256 $temp
            if ($hash -ne $EasyTierHashes[$arch][$file]) {
                Remove-Item -LiteralPath $temp -Force
                throw "EasyTier 组件哈希校验失败：$file（$hash）"
            }
            $target = Join-Path $archCache $file
            Move-Item -LiteralPath $temp -Destination $target -Force
        }
    } finally {
        $zip.Dispose()
    }
    Write-Host 'EasyTier 组件下载并校验完成'
}

# ---- 3. 组装并压缩 ----
$stageRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("ayaka-collab-lite-rs-$Platform-" + [Guid]::NewGuid().ToString('N'))
$stage = Join-Path $stageRoot 'AyakaCollabLite-Rust'
New-Item -ItemType Directory -Path $stage -Force | Out-Null
$cliPath = Join-Path (Split-Path -Parent $exePath) 'ayaka.exe'
Copy-Item -LiteralPath $cliPath -Destination (Join-Path $stage 'ayaka.exe')
Copy-Item -LiteralPath $exePath -Destination (Join-Path $stage 'collab-lite.exe')
Copy-Item -LiteralPath (Join-Path $root '../collab-lite/Update-CollabLite.ps1') -Destination $stage
Copy-Item -LiteralPath (Join-Path $root 'README.txt') -Destination (Join-Path $stage 'README.txt')

$stageEasyDir = Join-Path $stage 'easytier'
New-Item -ItemType Directory -Path $stageEasyDir -Force | Out-Null
foreach ($file in $EasyTierFiles) {
    Copy-Item -LiteralPath (Join-Path $archCache $file) -Destination (Join-Path $stageEasyDir $file) -Force
}

New-Item -ItemType Directory -Path $OutDir -Force | Out-Null
$zipPath = Join-Path $OutDir "AyakaCollabLite-Rust_${Version}_${Platform}.zip"
if (Test-Path -LiteralPath $zipPath) { Remove-Item -LiteralPath $zipPath -Force }
Add-Type -AssemblyName System.IO.Compression.FileSystem | Out-Null
[System.IO.Compression.ZipFile]::CreateFromDirectory(
    $stageRoot, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)

Remove-Item -LiteralPath $stageRoot -Recurse -Force

$hash = Get-Sha256 $zipPath
$sidecar = "$zipPath.sha256"
[System.IO.File]::WriteAllText($sidecar, "$hash  $(Split-Path -Leaf $zipPath)`n", (New-Object System.Text.UTF8Encoding($false)))

$sizeMb = [math]::Round((Get-Item -LiteralPath $zipPath).Length / 1MB, 1)
Write-Host ("协作轻量端（Rust）产物：{0}（{1} MB）" -f $zipPath, $sizeMb)
Write-Host ("SHA256：{0}" -f $hash)
