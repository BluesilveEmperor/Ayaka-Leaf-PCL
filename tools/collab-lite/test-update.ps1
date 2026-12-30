#requires -Version 5.1
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Update-CollabLite.ps1')
function Assert-Update($Condition, $Label) {
    if (!$Condition) { throw "FAIL $Label" }
    Write-Host "PASS $Label"
}

$folder = 'AyakaCollabLite-Rust'
$data = @{ assets = @(
    @{ name = 'AyakaLauncher_Release_x64.exe' },
    @{ name = 'AyakaCollabLite_9.9.9_x64.zip' },
    @{ name = 'AyakaCollabLite-Rust_9.9.9_arm64.zip' },
    @{ name = 'AyakaCollabLite-Rust_9.9.9_x64.zip.sha256' },
    @{ name = 'AyakaCollabLite-Rust_1.9.0_x64.zip' },
    @{ name = 'AyakaCollabLite-Rust_1.10.0_x64.zip' }
) }
Assert-Update ((Get-LiteAsset $data $folder x64).Version -eq [version]'1.10.0') 'numeric version, flavor, arch and extension'
Assert-Update (!(Get-LiteAsset $data AyakaCollabLite arm64)) 'missing client'
$tempRoot = [IO.Path]::GetTempPath()
$root = Join-Path $tempRoot ('ayaka-update-test-' + [guid]::NewGuid().ToString('N'))
$stage = Join-Path $root 'stage'
[void][IO.Directory]::CreateDirectory($stage)
try {
    $payload = Join-Path $root 'payload'
    [void][IO.Directory]::CreateDirectory((Join-Path $payload $folder))
    $files = @('client.exe','README.txt')
    foreach ($file in $files + 'guest-id.txt') {
        [IO.File]::WriteAllText((Join-Path $root $file), 'old')
        [IO.File]::WriteAllText((Join-Path $payload "$folder/$file"), 'new')
    }
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $sourceZip = Join-Path $root 'source.zip'
    [IO.Compression.ZipFile]::CreateFromDirectory($payload,$sourceZip)
    function Invoke-WebRequest($Uri, $OutFile, $TimeoutSec, [switch]$UseBasicParsing) {
        [IO.File]::Copy($sourceZip, $OutFile, $true)
    }
    $zip = Join-Path $stage 'download.zip'
    $asset = @{ name='fixture.zip'; browser_download_url="https://github.com/$repo/releases/download/v3/fixture.zip"
        digest=('sha256:' + ('0' * 64)) }
    $failed = $false
    try { Save-LiteZip $data $asset $zip } catch { $failed = $true }
    Assert-Update $failed 'checksum mismatch'
    $asset.digest = 'sha256:' + (Get-FileHash -LiteralPath $sourceZip).Hash
    Save-LiteZip $data $asset $zip
    Expand-LiteFiles $zip $folder $files $stage
    Assert-Update (!(Test-Path (Join-Path $stage 'guest-id.txt'))) 'unexpected files ignored'
    $failed = $false
    try { Install-LiteFiles $root $stage $files { throw 'restart failed' } } catch { $failed = $true }
    Assert-Update ($failed -and ([IO.File]::ReadAllText((Join-Path $root 'client.exe')) -eq 'old') -and
        ([IO.File]::ReadAllText((Join-Path $root 'README.txt')) -eq 'old')) 'rollback after failed restart'
    Expand-LiteFiles $zip $folder $files $stage
    Install-LiteFiles $root $stage $files {}
    Assert-Update (([IO.File]::ReadAllText((Join-Path $root 'client.exe')) -eq 'new') -and
        ([IO.File]::ReadAllText((Join-Path $root 'guest-id.txt')) -eq 'old')) 'verified install preserving identity'
} finally {
    if ([IO.Path]::GetDirectoryName($root) -eq $tempRoot.TrimEnd('\') -and
        [IO.Path]::GetFileName($root) -match '^ayaka-update-test-[0-9a-f]{32}$') {
        Remove-Item -LiteralPath $root -Recurse -Force
    }
}
