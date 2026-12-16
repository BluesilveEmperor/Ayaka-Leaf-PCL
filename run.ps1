# AyakaLauncher 日常开发运行脚本
# ---------------------------------------------------------------------------
# 编译（bin\Release）→ 同步到 dist\（本机日常运行目录）→ 启动 dist\AyakaLauncher.exe。
#
# 为什么要经过 dist\：
#   直接运行 bin\Release 下的 exe 会锁住编译输出，启动器开着时
#   dotnet build 报 MSB3027（文件被占用）。dist\ 与编译输出分离后，
#   启动器随时开着都不影响编译；同步时对被占用文件自动
#   “改名旧的、写入新的”（Windows 允许改名运行中的 exe/dll），
#   重启启动器即用上新版本。
#
# 数据布局（与 release.ps1 的本机运行布局一致）：
#   dist\AyakaLauncher.exe   —— 运行入口
#   dist\PCL\、dist\data\    —— 应用数据（与 exe 同目录，随启动器走）
#   dist\runtime\            —— 仓库 runtime\ 的 junction（不占额外空间）
#
# 用法：pwsh run.ps1 [-NoBuild] [-NoLaunch]
param(
    [switch]$NoBuild,
    [switch]$NoLaunch
)

$ErrorActionPreference = 'Stop'
# 控制台编码：避免中文在非 conhost 终端里乱码（与 release.ps1 一致）
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
$root = $PSScriptRoot
$bin = Join-Path $root 'Plain Craft Launcher 2\bin\Release\net10.0-windows\win-x64'
$dist = Join-Path $root 'dist'
$exe = Join-Path $dist 'AyakaLauncher.exe'

# 旧习惯兜底：从编译输出目录运行会锁住输出，直接阻止并引导
$runningFromBin = Get-Process AyakaLauncher -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($bin, [StringComparison]::OrdinalIgnoreCase) }
if ($runningFromBin) {
    throw "启动器正从编译输出目录运行（$bin），这会锁住编译输出。请先关闭它，以后统一用本脚本（dist\）运行。"
}

# ---- 1. 编译 ----
if (-not $NoBuild) {
    Write-Host '编译 Release win-x64…'
    dotnet build (Join-Path $root 'Plain Craft Launcher 2\Plain Craft Launcher 2.csproj') -c Release -p:Platform=x64
    if ($LASTEXITCODE -ne 0) { throw '编译失败' }
}
if (-not (Test-Path $bin)) { throw "未找到编译输出：$bin" }

# ---- 2. dist 首次初始化：runtime junction + 从 bin 迁移数据目录 ----
if (-not (Test-Path $dist)) {
    New-Item -ItemType Directory -Path $dist -Force | Out-Null
    Write-Host "初始化运行目录：$dist"
}
if (-not (Test-Path (Join-Path $dist 'runtime'))) {
    New-Item -ItemType Junction -Path (Join-Path $dist 'runtime') -Target (Join-Path $root 'runtime') | Out-Null
}
foreach ($dataDir in @('PCL', 'data')) {
    if ((Test-Path (Join-Path $bin $dataDir)) -and -not (Test-Path (Join-Path $dist $dataDir))) {
        Move-Item (Join-Path $bin $dataDir) (Join-Path $dist $dataDir)
        Write-Host "已迁移数据目录：$dataDir → dist"
    }
}

# ---- 3. 清理上次“改名兜底”留下的 .old_*（仍被占用的自动跳过）----
Get-ChildItem $dist -Recurse -File -Filter '*.old_*' -ErrorAction SilentlyContinue |
    Remove-Item -Force -ErrorAction SilentlyContinue

# ---- 4. 同步编译输出 → dist（跳过数据目录与 runtime junction）----
# robocopy 快路径；失败（启动器运行中占用 exe/dll）时逐文件改名兜底
robocopy $bin $dist /E /XJ /XD PCL data runtime /R:0 /W:0 /NFL /NDL /NJH /NJS /NP | Out-Null
if ($LASTEXITCODE -ge 8) {
    Write-Host '部分文件被运行中的启动器占用，逐文件改名同步…'
    $binFull = (Resolve-Path $bin).Path
    $distFull = (Resolve-Path $dist).Path
    Get-ChildItem $bin -Recurse -File | Where-Object {
        $_.FullName.Substring($binFull.Length + 1) -notmatch '^(PCL|data|runtime)[\\/]'
    } | ForEach-Object {
        $rel = $_.FullName.Substring($binFull.Length + 1)
        $dst = Join-Path $distFull $rel
        $dstDir = Split-Path $dst -Parent
        if (-not (Test-Path $dstDir)) { New-Item -ItemType Directory -Path $dstDir -Force | Out-Null }
        $stale = -not (Test-Path $dst) -or
            (Get-Item $dst).Length -ne $_.Length -or
            (Get-Item $dst).LastWriteTime -lt $_.LastWriteTime
        if ($stale) {
            try {
                Copy-Item $_.FullName $dst -Force
            } catch {
                # Windows 允许改名运行中的文件：旧的改名让路，新文件就位
                Move-Item $dst "$dst.old_$(Get-Random)" -Force
                Copy-Item $_.FullName $dst -Force
            }
        }
    }
}

# ---- 5. 启动 ----
$running = Get-Process AyakaLauncher -ErrorAction SilentlyContinue |
    Where-Object { $_.Path -and $_.Path.StartsWith($dist, [StringComparison]::OrdinalIgnoreCase) }
if ($running) {
    Write-Host "已同步到 dist\（启动器正在运行，重启启动器后即用新版本）：$exe"
} elseif ($NoLaunch) {
    Write-Host "已同步：$exe"
} else {
    Write-Host "启动 $exe"
    Start-Process $exe -WorkingDirectory $dist
}
