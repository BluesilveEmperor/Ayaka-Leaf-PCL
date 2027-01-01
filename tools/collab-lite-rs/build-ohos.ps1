param(
    [string]$Studio = 'D:\Program Files\DevEco Studio',
    [string]$Toolchain = 'stable-x86_64-pc-windows-msvc'
)
$ErrorActionPreference = 'Stop'
$env:DEVECO_SDK_HOME = Join-Path $Studio 'sdk'
$env:JAVA_HOME = Join-Path $Studio 'jbr'
$env:NODE_HOME = Join-Path $Studio 'tools/node'
$env:Path = "$env:NODE_HOME;$env:JAVA_HOME/bin;$env:Path"
$nativeRoot = Join-Path $Studio 'sdk/default/openharmony/native'
$env:CARGO_TARGET_AARCH64_UNKNOWN_LINUX_OHOS_LINKER = "$nativeRoot/llvm/bin/clang.exe"
$env:CARGO_ENCODED_RUSTFLAGS = @('-C','link-arg=--target=aarch64-linux-ohos','-C',"link-arg=--sysroot=$nativeRoot/sysroot") -join [char]31
$target = 'aarch64-unknown-linux-ohos'
Push-Location $PSScriptRoot
try {
    & "$env:USERPROFILE/.cargo/bin/rustup.exe" target add --toolchain $Toolchain $target
    if ($LASTEXITCODE) { throw '请安装支持 OHOS 的 Rust 工具链' }
    & "$env:USERPROFILE/.cargo/bin/cargo.exe" "+$Toolchain" build --release --locked --no-default-features --bin ayaka --target $target
    if ($LASTEXITCODE) { throw '鸿蒙命令行端构建失败' }
    $out = New-Item -ItemType Directory -Force -Path 'target/portable'
    & "$nativeRoot/llvm/bin/llvm-strip.exe" -o "$out/ayaka-ohos-arm64" "target/$target/release/ayaka"
    if ($LASTEXITCODE) { throw '鸿蒙 CLI 导出失败' }
    Set-Location harmony
    & "$Studio/tools/hvigor/bin/hvigorw.bat" --mode module -p product=default -p module=entry@default assembleHap --no-daemon
    if ($LASTEXITCODE) { throw '鸿蒙 HAP 构建失败' }
    $hap = Get-ChildItem 'entry/build/default/outputs/default/entry-default-*.hap' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    if (!$hap) { throw '缺少 HAP 产物' }
    Copy-Item $hap.FullName $out.FullName -Force
    Write-Host "已输出 $out，HAP 文件为 $($hap.Name)"
} finally {
    Pop-Location
}
