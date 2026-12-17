# AyakaLauncher 发布打包脚本
# ---------------------------------------------------------------------------
# 默认产出：
#   release\AyakaLauncher_<配置>_<平台>.exe   —— 可执行文件（命名与 Release 附件对齐）
#   release\runtime.zip                       —— 内嵌运行时（含全部 Overleaf 镜像变体
#                                                及 git-bridge / mongo-8.0 / redis-7；
#                                                可用 -Images 精选变体控制体积；主镜像
#                                                约 3.5GB，超过 GitHub 普通仓库 100MB
#                                                单文件限制，故不入库）
# Release 不再附带运行时包；对外分发统一使用网盘提供的 runtime.7z，
# 本机生成的 release\runtime.zip 仅供整合包与离线分发，不上传到 Release。
#
# 可选产出（-WithBundle）：
#   release\AyakaLauncher_<版本>_<配置>_<平台>.zip —— exe + runtime 的整合包
#
# -Images 镜像变体白名单（runtime.zip 与整合包均生效）：
#   逗号分隔的 Overleaf 变体：2026 / hs / 2025 / 2024 / 2023 / 2022，或 all（默认，全部打包）。
#   其中 2026 即启动器里的「完整版」（sharelatex-server-pro-tex2026.tar.gz，
#   TeX Live 2026 主镜像，镜像 tag 仍为 sharelatex/sharelatex:server-pro）。
#   变体 tar.gz 与其 .sha256 伴生成对打包或成对跳过；mongo/redis/git-bridge 等
#   基础镜像始终打包。选中的变体包缺失时直接报错（避免产出残缺运行时）。
#
# 镜像变体校验（0.3 前置检查）：
#   runtime\images\images-manifest.json 在时，逐一校验清单声明的镜像包
#   （多变体主镜像：完整版 sharelatex-server-pro-tex2026 /
#     高中版 sharelatex-server-pro-hs / 年度变体 sharelatex-server-pro-tex2025 /
#     sharelatex-server-pro-tex2024 / sharelatex-server-pro-tex2023 /
#     sharelatex-server-pro-tex2022）
#   与 .sha256 伴生文件一致，防止产出残缺或被篡改的运行时包。
#   清单声明但本地缺失的镜像包仅告警（可能已归档或经网盘分发）；
#   -Images 选中的变体缺失时仍直接报错。
#
# 轻量协作客户端安装包（US9）：
#   release\AyakaCollabLite_<版本>_<平台>.zip（≤ 50MB）+ .sha256。
#   已存在则校验哈希后纳入产物清单；-WithCollabLite 时先经
#   tools\collab-lite\build-collab-lite.ps1 构建（首次需联网下载 EasyTier 组件）。
#
# Rust 版协作轻量端（tools\collab-lite-rs）：
#   release\AyakaCollabLite-Rust_<版本>_<平台>.zip + .sha256。
#   已存在则校验哈希后纳入产物清单；-WithRustCollabLite 时先经
#   tools\collab-lite-rs\package.ps1 构建（首次需联网下载 EasyTier 组件）。
#
# 本机运行目录：dist\ 存在时（本机日常运行布局），发布后自动同步新 exe 到
# dist\AyakaLauncher.exe；exe 被占用（启动器正在运行）时只告警不失败。
#
# 本机日常运行请用 dist\（junction，不占额外空间）；
# 对外发布只用本脚本产出的 exe，运行时包由网盘 runtime.7z 分发。
#
# 目标平台默认 auto：自动探测本机处理器架构（x86_64/AMD64 → x64，
# ARM64/AArch64 → arm64），显式指定 -Platform x64/arm64 可覆盖；
# runtime.zip 与 CPU 架构无关，任意目标平台均会产出（通用运行时包）。
#
# 输出行为：
#   dotnet publish 仅在失败时输出 MSBuild 日志，成功时保持安静（不刷 warning）；
#   打包 runtime.zip / 整合包时显示字节级进度条（Write-Progress）。
#
# 用法：pwsh release.ps1 [-Configuration Release] [-Platform auto]
#                      [-WithBundle] [-Images 2026,hs,2025,2024,2023,2022|all]
#                      [-WithCollabLite] [-WithRustCollabLite]
param(
    [string]$Configuration = 'Release',
    [string]$Platform = 'auto',
    [switch]$WithBundle,
    [string]$Images = 'all',
    [switch]$WithCollabLite,
    [switch]$WithRustCollabLite
)

$ErrorActionPreference = 'Stop'
# 控制台编码：Windows PowerShell 5.1 重定向/管道输出默认走系统 ANSI（GBK），
# 在 Git Bash / VS Code 等 UTF-8 终端里跑会把中文刷成乱码；
# 显式切到 UTF-8 修复（交互式 conhost 走 WriteConsoleW，不受影响）。
[Console]::OutputEncoding = [System.Text.Encoding]::UTF8
$OutputEncoding = [System.Text.Encoding]::UTF8
$root = $PSScriptRoot
$artifact = Join-Path $root 'artifact'
$releaseDir = Join-Path $root 'release'
$runtimeDir = Join-Path $root 'runtime'
$runtimeImages = Join-Path $runtimeDir 'images'
# 2026 主镜像 tar.gz 已更名（sharelatex-server-pro → sharelatex-server-pro-tex2026，
# 与 2025/2024 命名对齐）；git-bridge.tar.gz 为 Git-Bridge / MCP / 三方同步的
# 必选镜像（启用对应功能时容器必需）
$requiredImages = @('sharelatex-server-pro-tex2026.tar.gz', 'git-bridge.tar.gz', 'mongo-8.0.tar.gz', 'redis-7.tar.gz')
# Overleaf 镜像变体注册表（-Images 白名单的合法取值）。
# 与 PCL.Core\Ayakaleaf\AyakaleafService.cs 的 OverleafVariants 保持同步；
# 注意 id 映射：release 侧 "2026" 对应启动器注册表里的 "full"（同一 tarball，
# release 侧按年份命名）；hs/2025/2024/2023/2022 与启动器 id 一致。
# 数字样式的键必须加引号（裸 2026= 会成为 int 键，字符串查找会失配）。
# 变体 tar.gz 与其 .sha256 伴生在打包过滤时成对取舍。
$overleafVariantTarballs = @{
    '2026' = 'sharelatex-server-pro-tex2026.tar.gz'
    hs     = 'sharelatex-server-pro-hs.tar.gz'
    '2025' = 'sharelatex-server-pro-tex2025.tar.gz'
    '2024' = 'sharelatex-server-pro-tex2024.tar.gz'
    '2023' = 'sharelatex-server-pro-tex2023.tar.gz'
    '2022' = 'sharelatex-server-pro-tex2022.tar.gz'
}

# 压缩所需程序集（Windows PowerShell 5.1 自带）
Add-Type -AssemblyName System.IO.Compression | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem | Out-Null

# ---- 流式压缩一组条目到 zip，带字节级进度条 ----
# tar.gz 等已压缩数据用 Fastest（对已 gzip 内容再压缩几乎无收益，可大幅提速），
# 其余文件用 Optimal；每 250ms 刷新一次 Write-Progress。
function Compress-Entries {
    param(
        [string]$ZipPath,
        [string]$Activity,
        [System.Collections.IList]$Entries
    )
    if (Test-Path $ZipPath) { Remove-Item $ZipPath -Force }
    if ($entries.Count -eq 0) { throw "没有可打包的条目：$ZipPath" }
    $totalBytes = [long](($entries | ForEach-Object { (Get-Item -LiteralPath $_.Src).Length } | Measure-Object -Sum).Sum)
    if ($totalBytes -le 0) { $totalBytes = 1 }
    $doneBytes = [long]0
    $lastReport = [datetime]::MinValue
    $zip = [System.IO.Compression.ZipFile]::Open($ZipPath, [System.IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($e in $entries) {
            $level = if ($e.Name -match '\.(gz|tgz|zip|7z|rar|png|jpe?g|webp|mp4|vhdx)$') {
                [System.IO.Compression.CompressionLevel]::Fastest
            } else {
                [System.IO.Compression.CompressionLevel]::Optimal
            }
            $entry = $zip.CreateEntry($e.Name, $level)
            $src = [IO.File]::OpenRead($e.Src)
            try {
                $dst = $entry.Open()
                try {
                    $buf = New-Object byte[] (4MB)
                    while (($n = $src.Read($buf, 0, $buf.Length)) -gt 0) {
                        $dst.Write($buf, 0, $n)
                        $doneBytes += $n
                        $now = [datetime]::Now
                        if (($now - $lastReport).TotalMilliseconds -ge 250) {
                            $pct = [math]::Min(100, [int](100.0 * $doneBytes / $totalBytes))
                            Write-Progress -Activity $Activity `
                                -Status ("{0}　{1:N0} / {2:N0} MB（{3}%）" -f $e.Name, ($doneBytes / 1MB), ($totalBytes / 1MB), $pct) `
                                -PercentComplete $pct
                            $lastReport = $now
                        }
                    }
                } finally { $dst.Dispose() }
            } finally { $src.Dispose() }
        }
    } finally { $zip.Dispose() }
    Write-Progress -Activity $Activity -Completed
}

# runtime 目录文件 → 条目列表（zip 内前缀 runtime/，与原 bsdtar 产物一致）。
# $SelectedVariants 为 $null → 打包全部（现状）；否则 Overleaf 变体镜像按白名单
# 过滤：变体 tar.gz 与其 .sha256 伴生成对打包或成对跳过，其余文件不受影响。
function Get-RuntimeEntries {
    param([AllowNull()][hashtable]$SelectedTarballs)
    $skipTarballs = $null
    if ($null -ne $SelectedTarballs) {
        $skipTarballs = @($overleafVariantTarballs.Values | Where-Object { $_ -notin $SelectedTarballs.Values })
    }
    Get-ChildItem -LiteralPath $runtimeDir -Recurse -File | Sort-Object FullName | ForEach-Object {
        $rel = $_.FullName.Substring($runtimeDir.Length).TrimStart('\', '/').Replace('\', '/')
        if ($null -ne $skipTarballs) {
            $lower = $_.Name.ToLowerInvariant()
            if ($lower -in $skipTarballs) { return }
            if ($lower.EndsWith('.sha256')) {
                $tarball = $lower.Substring(0, $lower.Length - '.sha256'.Length) + '.tar.gz'
                if ($tarball -in $skipTarballs) { return }
            }
        }
        @{ Src = $_.FullName; Name = ('runtime/' + $rel) }
    }
}

# ---- 解析 -Images 白名单：all/空 → $null（全部）；否则校验并返回 tar.gz 集 ----
# 未知变体 id、或选中变体的 tar.gz 缺失时直接报错（避免产出残缺运行时包）。
function Resolve-ImageVariants {
    param([string]$Spec)
    if ([string]::IsNullOrWhiteSpace($Spec) -or $Spec.Trim().ToLowerInvariant() -eq 'all') {
        return $null
    }
    $ids = @($Spec.Split(',') | ForEach-Object { $_.Trim().ToLowerInvariant() } | Where-Object { $_ })
    $unknown = @($ids | Where-Object { -not $overleafVariantTarballs.ContainsKey($_) })
    if ($unknown.Count -gt 0) {
        throw "-Images 含未知变体：$($unknown -join ', ')；可选值：$(($overleafVariantTarballs.Keys -join ', ')) 或 all"
    }
    $missing = @($ids | ForEach-Object { $overleafVariantTarballs[$_] } | Where-Object {
            -not (Test-Path (Join-Path $runtimeImages $_))
        })
    if ($missing.Count -gt 0) {
        throw "-Images 选中变体的镜像包缺失：$($missing -join '; ')。请先经 tools\runtime\build-images.py 导出，或调整 -Images。"
    }
    $selected = @{}
    foreach ($id in $ids) { $selected[$id] = $overleafVariantTarballs[$id] }
    return $selected
}

# ---- 平台自动探测：x86_64/AMD64 → x64；ARM64/AArch64 → arm64 ----
# PROCESSOR_ARCHITEW6432 优先——WOW64 下它才是 OS 真实架构
# （x64 进程跑在 ARM64 Windows 模拟层下时同样适用）。
function Get-DetectedPlatform {
    $raw = $env:PROCESSOR_ARCHITEW6432
    if (-not $raw) { $raw = $env:PROCESSOR_ARCHITECTURE }
    $arch = "$raw".Trim().ToUpperInvariant()
    switch ($arch) {
        'AMD64'   { return @{ Target = 'x64';   Raw = $raw } }
        'X86_64'  { return @{ Target = 'x64';   Raw = $raw } }
        'X64'     { return @{ Target = 'x64';   Raw = $raw } }
        'ARM64'   { return @{ Target = 'arm64'; Raw = $raw } }
        'AARCH64' { return @{ Target = 'arm64'; Raw = $raw } }
        'X86'     { throw '检测到 32 位 x86 系统；AyakaLauncher 需要 64 位 Windows（x64 / ARM64）。' }
        default   { throw "无法识别本机处理器架构：$raw；请用 -Platform 显式指定 x64 或 arm64。" }
    }
}

if ($Platform -eq 'auto') {
    $detected = Get-DetectedPlatform
    $Platform = $detected.Target
    Write-Host ("自动探测本机架构：{0} → 目标平台 {1}" -f $detected.Raw, $Platform)
}

# ---- 0. 前置校验 ----
# 0.1 项目根必须存在 runtime 目录；缺失时提示先获取网盘分发的 runtime.7z。
if (-not (Test-Path -LiteralPath $runtimeDir -PathType Container)) {
    throw "未检测到项目根目录下的 runtime\ 目录（$runtimeDir）。请先从网盘下载 runtime.7z 并解压到项目根目录后，再运行 release.ps1。"
}

# 0.2 runtime/images 四个镜像必须齐备，避免产出残缺的运行时包。
foreach ($image in $requiredImages) {
    $imagePath = Join-Path $runtimeImages $image
    if (-not (Test-Path $imagePath)) {
        throw "缺少运行时镜像：$imagePath。请先补齐镜像包（可从网盘 runtime.7z 解压到 runtime\ 目录）后重试。"
    }
}

# 0.3 镜像变体清单校验（多变体主镜像产物：完整版 server-pro /
# 高中版 server-pro-hs / 年度变体 server-pro-2025、server-pro-2024、
# server-pro-2023、server-pro-2022）。
# 清单存在 → 逐条核对：tar.gz 存在时校验 .sha256 伴生一致（防残缺/防篡改，不一致即失败）；
# tar.gz 缺失时仅告警跳过（镜像可能已归档或经网盘分发，打包子集由 -Images 决定，
# 选中变体缺失由 Resolve-ImageVariants 报错兜底）；清单缺失 → 旧版 runtime 布局，仅告警不阻断。
$imagesManifestPath = Join-Path $runtimeImages 'images-manifest.json'
if (Test-Path $imagesManifestPath) {
    $imagesManifest = Get-Content $imagesManifestPath -Raw | ConvertFrom-Json
    $manifestEntries = @($imagesManifest.PSObject.Properties)
    $checkedCount = 0
    $missingEntries = @()
    foreach ($prop in $manifestEntries) {
        $entry = $prop.Value
        $tarPath = Join-Path $runtimeImages $prop.Name
        if (-not (Test-Path $tarPath)) {
            $missingEntries += $prop.Name
            continue
        }
        # 边车命名与 AyakaleafService.VerifyTarballChecksum 一致：".tar.gz" → ".sha256"
        # （刻意不含 ".tar"，避免被部署流程的 *.tar* 通配误加载）
        $sidecarName = if ($prop.Name.ToLowerInvariant().EndsWith('.tar.gz')) {
            $prop.Name.Substring(0, $prop.Name.Length - '.tar.gz'.Length) + '.sha256'
        } else {
            $prop.Name + '.sha256'
        }
        $sidecar = Join-Path $runtimeImages $sidecarName
        if (-not (Test-Path $sidecar)) {
            throw "缺少镜像哈希伴生文件：$sidecar。请经 tools\runtime\build-images.ps1 重新导出镜像。"
        }
        $sidecarHash = (Get-Content $sidecar -Raw).Trim().Split(' ')[0]
        if ($sidecarHash -ne $entry.sha256) {
            throw "$($prop.Name) 的 .sha256 伴生文件与 images-manifest.json 不一致（$sidecarHash ≠ $($entry.sha256)）。请重新导出镜像。"
        }
        $checkedCount++
    }
    if ($missingEntries.Count -gt 0) {
        Write-Host '警告：清单声明但本地缺失的镜像包（打包请用 -Images 选择存在的变体）：'
        foreach ($name in $missingEntries) { Write-Host "  - $name" }
    }
    Write-Host ("镜像清单校验通过：{0}/{1} 个镜像包哈希一致（缺失 {2} 个仅告警）" -f $checkedCount, $manifestEntries.Count, $missingEntries.Count)
} else {
    Write-Host '警告：未找到 runtime\images\images-manifest.json（旧版 runtime 布局），跳过镜像清单校验。'
}

# 0.4 解析 -Images 白名单（$null = 全部打包）
$selectedTarballs = Resolve-ImageVariants -Spec $Images
if ($null -ne $selectedTarballs) {
    Write-Host ("-Images 白名单：{0}" -f (($selectedTarballs.Keys | Sort-Object) -join ', '))
}

# ---- 1. Release 发布（成功时保持安静，仅失败时输出 MSBuild 日志）----
Write-Host "发布 $Configuration/$Platform …"
Write-Progress -Activity 'AyakaLauncher 发布' -Status "[1/3] dotnet publish $Configuration/$Platform …" -PercentComplete 10
$publishOutput = dotnet publish (Join-Path $root 'Plain Craft Launcher 2\Plain Craft Launcher 2.csproj') `
    -p:Configuration=$Configuration -p:Platform=$Platform `
    -p:DeleteExistingFiles=true -o $artifact --no-self-contained --nologo -v q -clp:ErrorsOnly 2>&1
Write-Progress -Activity 'AyakaLauncher 发布' -Status "[1/3] dotnet publish $Configuration/$Platform …" -Completed
if ($LASTEXITCODE -ne 0) {
    $publishOutput | ForEach-Object { Write-Host $_ }
    throw "dotnet publish 失败（$LASTEXITCODE）"
}

# ---- 2. 复制 exe 到 release（命名与 Release 附件一致）----
$exe = Join-Path $artifact 'AyakaLauncher.exe'
if (-not (Test-Path $exe)) { throw "未找到 $exe" }
$version = (Get-Item $exe).VersionInfo.FileVersion -replace '\.0$', ''
New-Item -ItemType Directory -Path $releaseDir -Force | Out-Null

$publishedExe = Join-Path $releaseDir "AyakaLauncher_${Configuration}_${Platform}.exe"
Copy-Item $exe $publishedExe -Force

# ---- 2.5 同步本机运行目录 dist\（本机日常运行布局：exe + runtime 联接 + 数据）----
# dist 不存在时静默跳过（CI / 其他机器）；exe 被占用（启动器正在运行）时只告警不失败
$distDir = Join-Path $root 'dist'
if (Test-Path $distDir) {
    $distExe = Join-Path $distDir 'AyakaLauncher.exe'
    try {
        Copy-Item $exe $distExe -Force
        Write-Host "已同步本机运行目录：$distExe"
    } catch {
        Write-Host '警告：dist\AyakaLauncher.exe 被占用（启动器正在运行？），本次未同步；关闭启动器后重跑或手动复制 artifact\AyakaLauncher.exe。'
    }
}

# ---- 3. 打包 runtime.zip（字节级进度条；条目结构与原 bsdtar 产物一致）----
$zipRuntime = Join-Path $releaseDir 'runtime.zip'
$runtimeEntries = @(Get-RuntimeEntries -SelectedTarballs $selectedTarballs)
$runtimeTotalGB = [math]::Round((($runtimeEntries | ForEach-Object { (Get-Item -LiteralPath $_.Src).Length } | Measure-Object -Sum).Sum) / 1GB, 1)
Write-Host ("打包 runtime.zip（runtime 共 {0} GB，稍候）…" -f $runtimeTotalGB)
Compress-Entries -ZipPath $zipRuntime -Activity '打包 runtime.zip' -Entries $runtimeEntries

# ---- 3.5 轻量协作客户端安装包（US9）：构建（-WithCollabLite）或校验已有产物 ----
$collabLite = $null
if ($WithCollabLite) {
    Write-Host '构建协作轻量端安装包（tools\collab-lite）…'
    $buildScript = Join-Path $root 'tools\collab-lite\build-collab-lite.ps1'
    # 优先 pwsh（AGENTS 约定），缺失时退回 Windows PowerShell
    $pwshCmd = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($null -ne $pwshCmd) {
        & $pwshCmd.Source -NoProfile -ExecutionPolicy Bypass -File $buildScript -Platform $Platform
    } else {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $buildScript -Platform $Platform
    }
    if ($LASTEXITCODE -ne 0) {
        throw "构建轻量端安装包失败（$LASTEXITCODE）"
    }
}
$collabLite = Get-ChildItem -LiteralPath $releaseDir -Filter 'AyakaCollabLite_*_*.zip' -File -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($null -ne $collabLite) {
    # 校验伴生 .sha256（缺失则补生成；与清单/构建脚本同格式：<hash>␣␣<文件名>）
    $liteSidecar = "$($collabLite.FullName).sha256"
    $liteHash = (Get-FileHash -LiteralPath $collabLite.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    if (Test-Path $liteSidecar) {
        $liteSidecarHash = (Get-Content $liteSidecar -Raw).Trim().Split(' ')[0]
        if ($liteSidecarHash -ne $liteHash) {
            throw "轻量端安装包哈希与伴生 .sha256 不一致（$liteHash ≠ $liteSidecarHash），产物疑似损坏：$($collabLite.FullName)"
        }
    } else {
        [System.IO.File]::WriteAllText($liteSidecar, "$liteHash  $($collabLite.Name)`n", (New-Object System.Text.UTF8Encoding($false)))
        Write-Host "已补生成轻量端哈希伴生文件：$liteSidecar"
    }
    Write-Host ("轻量端安装包就绪：{0}" -f $collabLite.Name)
} else {
    Write-Host '警告：未找到轻量端安装包（release\AyakaCollabLite_*.zip）。可运行 tools\collab-lite\build-collab-lite.ps1 生成，或加 -WithCollabLite 随发布一并构建。'
}

# ---- 3.6 Rust 版协作轻量端（tools\collab-lite-rs）：构建（-WithRustCollabLite）或校验已有产物 ----
if ($WithRustCollabLite) {
    Write-Host '构建协作轻量端（Rust，tools\collab-lite-rs）…'
    $rustPackageScript = Join-Path $root 'tools\collab-lite-rs\package.ps1'
    $pwshCmd = Get-Command pwsh -ErrorAction SilentlyContinue
    if ($null -ne $pwshCmd) {
        & $pwshCmd.Source -NoProfile -ExecutionPolicy Bypass -File $rustPackageScript -Platform $Platform
    } else {
        & powershell -NoProfile -ExecutionPolicy Bypass -File $rustPackageScript -Platform $Platform
    }
    if ($LASTEXITCODE -ne 0) {
        throw "构建 Rust 轻量端安装包失败（$LASTEXITCODE）"
    }
}
$rustCollabLite = Get-ChildItem -LiteralPath $releaseDir -Filter "AyakaCollabLite-Rust_*_$Platform.zip" -File -ErrorAction SilentlyContinue |
    Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($null -ne $rustCollabLite) {
    $rustSidecar = "$($rustCollabLite.FullName).sha256"
    $rustHash = (Get-FileHash -LiteralPath $rustCollabLite.FullName -Algorithm SHA256).Hash.ToLowerInvariant()
    if (Test-Path $rustSidecar) {
        $rustSidecarHash = (Get-Content $rustSidecar -Raw).Trim().Split(' ')[0]
        if ($rustSidecarHash -ne $rustHash) {
            throw "Rust 轻量端哈希与伴生 .sha256 不一致（$rustHash ≠ $rustSidecarHash），产物疑似损坏：$($rustCollabLite.FullName)"
        }
    } else {
        [System.IO.File]::WriteAllText($rustSidecar, "$rustHash  $($rustCollabLite.Name)`n", (New-Object System.Text.UTF8Encoding($false)))
        Write-Host "已补生成 Rust 轻量端哈希伴生文件：$rustSidecar"
    }
    Write-Host ("Rust 轻量端安装包就绪：{0}" -f $rustCollabLite.Name)
} else {
    Write-Host '警告：未找到 Rust 版轻量端安装包（release\AyakaCollabLite-Rust_*.zip）。可运行 tools\collab-lite-rs\package.ps1 生成，或加 -WithRustCollabLite 随发布一并构建。'
}

# ---- 4. 可选：整合包（exe + runtime）----
$bundle = $null
if ($WithBundle) {
    $bundle = Join-Path $releaseDir "AyakaLauncher_${version}_${Configuration}_${Platform}.zip"
    $bundleTotalGB = [math]::Round(((Get-Item $exe).Length +
            (($runtimeEntries | ForEach-Object { (Get-Item -LiteralPath $_.Src).Length } | Measure-Object -Sum).Sum)) / 1GB, 1)
    Write-Host ("打包整合包（exe + runtime，共 {0} GB，稍候）…" -f $bundleTotalGB)
    $bundleEntries = @(@{ Src = (Join-Path $artifact 'AyakaLauncher.exe'); Name = 'AyakaLauncher.exe' }) + $runtimeEntries
    Compress-Entries -ZipPath $bundle -Activity '打包整合包' -Entries $bundleEntries
}

# ---- 5. 产物清单 ----
Write-Progress -Activity 'AyakaLauncher 发布' -Completed
Write-Host ''
Write-Host '==== 发布产物 ===='
$exeSize = [math]::Round((Get-Item $publishedExe).Length / 1MB, 2)
Write-Host ("  {0}（{1} MB）" -f $publishedExe, $exeSize)

$runtimeSize = [math]::Round((Get-Item $zipRuntime).Length / 1GB, 2)
Write-Host ("  {0}（{1} GB）" -f $zipRuntime, $runtimeSize)

if ($WithBundle) {
    $bundleSize = [math]::Round((Get-Item $bundle).Length / 1GB, 2)
    Write-Host ("  {0}（{1} GB）" -f $bundle, $bundleSize)
}

if ($null -ne $collabLite) {
    $liteSize = [math]::Round($collabLite.Length / 1MB, 2)
    Write-Host ("  {0}（{1} MB）+ .sha256" -f $collabLite.FullName, $liteSize)
}

if ($null -ne $rustCollabLite) {
    $rustLiteSize = [math]::Round($rustCollabLite.Length / 1MB, 2)
    Write-Host ("  {0}（{1} MB）+ .sha256" -f $rustCollabLite.FullName, $rustLiteSize)
}

Write-Host ''
Write-Host '发布完成。release\runtime.zip 仅供本机整合包与离线分发，不再随 Release 发布；运行时包统一由网盘 runtime.7z 分发。'