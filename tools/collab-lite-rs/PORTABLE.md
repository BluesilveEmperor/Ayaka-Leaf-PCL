# Ayaka 协作轻量端

解压后保留 easytier 子目录。Windows 使用 ayaka.exe 和 collab-lite.exe。macOS 与 Linux 在解压目录执行以下命令。

- `./ayaka doctor` 检查网络组件版本。默认从程序旁边的 easytier 目录加载 EasyTier 2.6.4。可以将 AYAKA_EASYTIER_DIR 指向包含 easytier-core 和 easytier-cli 的绝对目录。
- `./ayaka join --name Lin --open` 在终端隐藏输入邀请码。可以整段粘贴房主消息。--lang 接受工作台语言标签或从 1 开始的序号。加入后可输入 status、open 2、retry 或 quit。保持终端运行，结束时按 Ctrl+C。自动打开会使用一次性本机登录地址。
- `./ayaka join --stdin --name Lin` 从标准输入读取一行，适用于管道。保持前台连接直到收到停止信号。请避免将邀请码写进命令历史。
- `./ayaka ui` 启动本机网页图形端，浏览器未自动打开时请复制终端输出的完整链接。链接含临时控制密钥，请勿转发。关闭标签页后会话继续运行，点击「关闭轻量端」或在终端按 Ctrl+C 结束。AYAKA_NO_BROWSER=1 可抑制自动打开。
- 桌面包另带 `./collab-lite` 原生图形端。Linux 支持 X11、Wayland，中文需安装 Noto CJK 字体。macOS 应保留整个解压目录。
- 打开工作台后，把协作邮箱交给房主，由房主在项目分享中邀请你。房主换邀请码时，Unix 平台只自动读取相同邀请码下保存的凭据。新邀请码登录失败可改名重试，新账号需重新邀请。
- Windows 便携版使用程序所在目录与 DPAPI。Linux 默认使用 ~/.local/share/ayaka-collab，macOS 使用 ~/Library/Application Support/ayaka-collab。Unix 账号密码通过 XChaCha20-Poly1305 加密，密钥和账号在同一私有目录。AYAKA_DATA_DIR 可指定权限 700 的独立数据目录。请保护该目录以及其中的会话文件。

## 鸿蒙电脑

在融合开发引擎 openEuler 终端解压 linux-aarch64 包（按引擎实际架构选择），运行 `./ayaka doctor`，再运行 `AYAKA_NO_BROWSER=1 ./ayaka ui`。将完整临时地址粘贴到 Ayaka 协作 HAP，或在浏览器中打开。要求系统与引擎共享回环端口，包括临时工作台端口。工作台打开后可用「返回协作页」回到会话。退出界面后可在终端按 Ctrl+C 断开。

原生 OHOS ARM64 命令行程序需终端具备子进程执行权限、可写 HOME 与适配 OHOS 的 EasyTier 组件。若终端不支持隐藏输入，用 --stdin 从管道读取邀请码。HAP 是本机前端，在手机、平板、电脑上均依赖本机 ayaka ui 进程。仅安装 HAP 无法建立 EasyTier 网络。

## 构建

在 tools/collab-lite-rs 中运行，使用 Rust stable 和 Cargo.lock。Windows 执行 pwsh ./package.ps1 -Platform x64 或 arm64。macOS、Linux 使用 cargo build --release --locked 生成原生桌面端与命令行端。纯终端或网页界面加 --no-default-features --bin ayaka。Unix 打包需要 Python 3.11+，运行 python3 package-unix.py macos-aarch64 等，参数为 linux/macos 与 x86_64/aarch64 的组合。需要纯命令行包时加 --cli-only。脚本校验 EasyTier 官方压缩包摘要后再提取。原生 GUI 和 CLI 与 EasyTier 独立分发，请遵循 EasyTier 的许可条款，详见 https://github.com/EasyTier/EasyTier/tree/v2.6.4 。

鸿蒙应用在 DevEco Studio 中打开 harmony 项目，配置自己的调试签名后构建。命令行构建见 build-ohos.ps1。设备和引擎之间的本机端口需能双向访问。
