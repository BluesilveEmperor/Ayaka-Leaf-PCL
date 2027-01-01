#requires -Version 5.1
# Shared by the Rust and WinForms distributions. The parent reads one ASCII line.
param(
    [ValidateSet('Rust','PowerShell')][string]$Flavor,
    [version]$Current,
    [version]$Target,
    [int]$ParentId
)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$repo = 'BluesilveEmperor/Ayaka-Leaf-PCL'
$headers = @{ 'User-Agent' = 'AyakaCollabLite'; Accept = 'application/vnd.github+json' }

function Get-LiteAsset($Release, $Folder, $Arch) {
    if ($Release.draft -or $Release.prerelease) { throw 'Not a stable release' }
    $pattern = '^' + [regex]::Escape($Folder) + '_(\d+\.\d+\.\d+)_' + $Arch + '\.zip$'
    $Release.assets | ForEach-Object {
        if ($_.name -cmatch $pattern) {
            [pscustomobject]@{ Version = [version]$Matches[1]; Asset = $_ }
        }
    } | Sort-Object Version -Descending | Select-Object -First 1
}

function Get-LiteArch($File) {
    # Detect the installed build, including x64 clients running on ARM64 Windows.
    $reader = New-Object IO.BinaryReader([IO.File]::OpenRead($File))
    try {
        $reader.BaseStream.Position = 60
        $reader.BaseStream.Position = $reader.ReadInt32()
        if ($reader.ReadUInt32() -ne 0x4550) { throw 'Invalid PE' }
        switch ($reader.ReadUInt16()) {
            34404 { return 'x64' }
            43620 { return 'arm64' }
            default { throw 'Unsupported platform' }
        }
    } finally { $reader.Dispose() }
}

function Save-LiteZip($Release, $Asset, $File) {
    $url = $Asset.browser_download_url
    if (!$url.StartsWith("https://github.com/$repo/releases/download/") -or !$url.EndsWith('/' + $Asset.name)) {
        throw 'Unexpected release URL'
    }
    # Only trust the API digest or the original GitHub sidecar, never a mirror for both.
    if ($Asset.digest -match '^sha256:([0-9a-f]{64})$') {
        $hash = $Matches[1]
    } else {
        if (($url + '.sha256') -notin $Release.assets.browser_download_url) { throw 'Missing checksum' }
        $sidecar = Invoke-WebRequest -UseBasicParsing -Uri ($url + '.sha256') -TimeoutSec 25
        $value = [Text.Encoding]::ASCII.GetString($sidecar.RawContentStream.ToArray()).Trim()
        if ($value -notmatch '^([0-9a-f]{64})(?:\s+\S+)?$') { throw 'Invalid checksum' }
        $hash = $Matches[1]
    }
    foreach ($source in @($url, "https://ghfast.top/$url", "https://gh-proxy.com/$url")) {
        try {
            Invoke-WebRequest -UseBasicParsing -Uri $source -OutFile $File -TimeoutSec 100
            if ((Get-FileHash -LiteralPath $File -Algorithm SHA256).Hash -eq $hash) { return }
        } catch { continue }
    }
    throw 'Download or checksum failed'
}

function Expand-LiteFiles($ZipPath, $Folder, $Files, $Stage) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($ZipPath)
    try {
        foreach ($file in $Files) {
            $name = "$Folder/$file"
            $entries = @($zip.Entries | Where-Object { $_.FullName.Replace('\','/') -ceq $name })
            if ($entries.Count -ne 1 -or $entries[0].Length -le 0 -or $entries[0].Length -gt 100MB) {
                throw "Missing or invalid $name"
            }
            $dest = Join-Path $Stage $file
            [void][IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entries[0], $dest)
        }
    } finally { $zip.Dispose() }
}

function Install-LiteFiles($Root, $Stage, $Files, $Restart) {
    # Only replace packaged files. Keep guest-id, DPAPI credentials and local config in place.
    $done = @()
    try {
        foreach ($file in $Files) {
            $dest = Join-Path $Root $file
            $src = Join-Path $Stage $file
            if ([IO.File]::Exists($dest)) {
                [IO.File]::Replace($src, $dest, "$src.bak")
            } else {
                [IO.File]::Move($src, $dest)
            }
            $done += $file
        }
        & $Restart
    } catch {
        [array]::Reverse($done)
        foreach ($file in $done) {
            $backup = Join-Path $Stage "$file.bak"
            $dest = Join-Path $Root $file
            if ([IO.File]::Exists($backup)) { [IO.File]::Replace($backup, $dest, "$backup.failed") }
            else { [IO.File]::Delete($dest) }
        }
        throw
    }
}

if ($MyInvocation.InvocationName -eq '.') { return } # unit tests
$stage = $null
$replacing = $false
try {
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $folder = if ($Flavor -eq 'Rust') { 'AyakaCollabLite-Rust' } else { 'AyakaCollabLite' }
    $arch = Get-LiteArch (Join-Path $PSScriptRoot 'easytier/easytier-core.exe')
    $release = Invoke-RestMethod -Headers $headers -Uri "https://api.github.com/repos/$repo/releases/latest" -TimeoutSec 25
    $candidate = Get-LiteAsset $release $folder $arch
    if (!$candidate) { return 'MISSING' }
    if ($candidate.Version -le $Current) { return 'LATEST' }
    if (!$Target -or $candidate.Version -ne $Target) { return "NEW $($candidate.Version)" }

    $parent = Get-Process -Id $ParentId
    $files = @('README.txt','Update-CollabLite.ps1','easytier/easytier-core.exe','easytier/easytier-cli.exe','easytier/Packet.dll')
    if ($Flavor -eq 'Rust') {
        $files += 'collab-lite.exe'
    }
    else { $files += @('CollabLite.bat','CollabLite.ps1') }
    $stage = Join-Path $PSScriptRoot ('.update-' + [guid]::NewGuid().ToString('N'))
    [void][IO.Directory]::CreateDirectory($stage)
    $zipPath = Join-Path $stage 'download.zip'
    Save-LiteZip $release $candidate.Asset $zipPath
    if ($Flavor -eq 'Rust') {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $archive = [IO.Compression.ZipFile]::OpenRead($zipPath)
        try {
            if ($archive.Entries | Where-Object { $_.FullName.Replace('\','/') -ceq "$folder/ayaka.exe" }) {
                $files += 'ayaka.exe'
            }
        } finally { $archive.Dispose() }
    }
    Expand-LiteFiles $zipPath $folder $files $stage
    if ((Get-LiteArch (Join-Path $stage 'easytier/easytier-core.exe')) -ne $arch) { throw 'Wrong platform' }
    if ($parent.HasExited) { return }
    [Console]::WriteLine('READY')
    if (!$parent.WaitForExit(30000)) { return }
    $replacing = $true
    Install-LiteFiles $PSScriptRoot $stage $files {
        if ($Flavor -eq 'Rust') {
            Start-Process -FilePath (Join-Path $PSScriptRoot 'collab-lite.exe') -WorkingDirectory $PSScriptRoot
        } else {
            $scriptPath = Join-Path $PSScriptRoot 'CollabLite.ps1'
            Start-Process -FilePath "$PSHOME\powershell.exe" -WindowStyle Hidden -WorkingDirectory $PSScriptRoot -ArgumentList (
                '-NoProfile -ExecutionPolicy Bypass -STA -File "' + $scriptPath + '"')
        }
    }
    $replacing = $false
} catch {
    if (!$replacing) { return 'ERROR' }
    Add-Type -AssemblyName System.Windows.Forms
    [void][Windows.Forms.MessageBox]::Show("Update failed. Please reopen AyakaCollabLite. Backup folder: $stage", 'AyakaCollabLite')
} finally {
    if ($stage -and !$replacing -and [IO.Path]::GetDirectoryName($stage) -eq $PSScriptRoot -and
        [IO.Path]::GetFileName($stage) -match '^\.update-[a-f0-9]{32}$' -and (Test-Path -LiteralPath $stage)) {
        Remove-Item -LiteralPath $stage -Recurse -Force
    }
}
