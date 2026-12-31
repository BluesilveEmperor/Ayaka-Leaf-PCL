<h1 align="center">
  <img src=".github/readme/banner.svg" width="100%" alt="AyakaLauncher · LaTeX for Windows">
</h1>

<p align="center">
  <strong>简体中文</strong> &nbsp;·&nbsp; <a href="README-EN.md">English</a> &nbsp;·&nbsp; <a href="README-ZH_TW.md">繁體中文</a>
</p>

<p align="center">
  在 Windows 上运行自己的 Overleaf 服务，编写 LaTeX、预览 PDF，与队友实时协作。
</p>

<p align="center">
  <a href="#quick-start">本机部署</a> &nbsp;·&nbsp; <a href="#remote-collab">加入协作</a> &nbsp;·&nbsp; <a href="#project-export">PDF 与 ZIP</a> &nbsp;·&nbsp; <a href="#guides">使用指南</a>
</p>

## 下载 &nbsp; [v2.2.12](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/tag/v2.2.12)

| Windows 客户端 | x64 | ARM64 |
| --- | :---: | :---: |
| **AyakaLauncher** · 本机写作与房主部署 | [EXE](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaLauncher_Release_x64.exe) | [EXE](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaLauncher_Release_arm64.exe) |
| **AyakaCollabLite** · [异地加入](#collab-lite)（Rust 轻量端） | [ZIP](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaCollabLite-Rust_1.4.0_x64.zip) | [ZIP](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaCollabLite-Rust_1.4.0_arm64.zip) |

**首次部署**还需下载[运行时镜像](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd)（提取码 `Lkmd`，约 4.5 GB）。<br>
**同一局域网**的队友直接用浏览器打开房主提供的地址。

> **v2.2.12** · 本地同步支持逐段合并和草稿 PDF 试编译。队友可在编辑器查看同步活动。房主更新后请重启服务，旧版轻量端请手动升级至 1.4.0。[更新说明](.github/release-notes/v2.2.12.md)

<a id="quick-start"></a>

## 本机部署

推荐使用 Windows 10 21H2 及以上版本或 Windows 11。只加入协作的队友可[跳过部署](#remote-collab)。

1. **准备环境**。安装与启动器架构一致的 [.NET 10 Desktop Runtime](https://get.dot.net/10)。在管理员 PowerShell 中依次运行以下命令，确保 WSL 版本为 3.0 或更高。

   ```powershell
   wsl --install --no-distribution
   wsl --update
   ```

2. **下载镜像**。在网盘的 `runtimes/` 下，下载「通用镜像」中的 7 个文件，再从「按年份分的镜像」中选一个年份，下载其中的 2 个文件。默认选 `TeXLive2026`。

3. **放置镜像**。在启动器 EXE 旁新建 `runtime\images\`，把 9 个文件直接放进去，保留 `.tar.gz` 压缩格式，不要嵌套年份文件夹。

4. **打开工作台**。运行启动器，注册本地账号并登录。若选了其他年份，先在「镜像」页切换年份。进入「服务」页，依次点击「开始部署」→「启动 Ayakaleaf」→「打开工作台」。

   ![服务页左侧可启动 Ayakaleaf 和打开工作台，右侧可检查环境、管理宏包和打开模板画廊](.github/readme/launcher.png)

<details>
<summary><strong>镜像目录示例、校验与备用下载</strong></summary>

![镜像页可选择高中版或不同 TeX Live 年份的完整版，并查看对应的镜像文件名](.github/readme/runtime.png)

### 主下载源（网盘）

运行时镜像通过**百度网盘**分享分发。**当前网盘已改为「通用基础镜像 + 按 TeX Live 年份拆分的主镜像」散装 `.tar.gz` 文件（附同名 `.sha256`）**，不再按启动器版本建立文件夹，也不再提供单一整包 `runtime.7z`（如分享页文件同步有延迟，以页面实际文件为准）：

分享链接：[Ayaka-Leaf-PCL（百度网盘，提取码 `Lkmd`）](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd)

**分享页目录结构**（位于分享根目录 `Ayaka-Leaf-PCL/` 下的 `runtimes/` 中）：

```
runtimes/
├─ 通用镜像/                                # 所有年份共用，只需下载一次（合计约 730MB）
│  ├─ git-bridge.tar.gz + .sha256          # 约 387MB，Git-Bridge / 三方同步基础包
│  ├─ mongo-8.0.tar.gz + .sha256           # 约 300MB，MongoDB 8.0
│  ├─ redis-7.tar.gz + .sha256             # 约 42MB，Redis 7
│  └─ images-manifest.json                 # 镜像清单（离线包核对与打包校验用）
└─ 按年份分的镜像/                            # 按 TeX Live 年份任选，一年一个目录
   ├─ TeXLive2026/  → sharelatex-server-pro-tex2026.tar.gz + .sha256（约 3.5GB，默认推荐）
   ├─ TeXLive2025/  → sharelatex-server-pro-tex2025.tar.gz + .sha256（约 3.3GB）
   ├─ TeXLive2024/  → sharelatex-server-pro-tex2024.tar.gz + .sha256（约 3.2GB）
   ├─ TeXLive2023/  → sharelatex-server-pro-tex2023.tar.gz + .sha256（约 3.2GB）
   └─ TeXLive2022/  → sharelatex-server-pro-tex2022.tar.gz + .sha256（约 3.0GB）
```

（分享根目录另有 `Launcher/` 目录用于备用主程序，以及历史遗留说明空目录，均可按需忽略。）

**下载与摆放步骤（关键：平铺到 `runtime\images\`）**：

1. **下载通用镜像**：进入 `runtimes/通用镜像/`，下载里面**全部 7 个文件**（3 个基础 `.tar.gz` + 3 个 `.sha256` + `images-manifest.json`）。
2. **下载所选年份主镜像**：进入 `runtimes/按年份分的镜像/TeXLive<年份>/` 下载该目录内的 `.tar.gz` 与同名 `.sha256` 两个文件。最省心选 **`TeXLive2026`**（对应启动器默认变体）；依赖旧版宏包行为可选 2025 / 2024 / 2023 / 2022，想保留多个年份也可多下几个目录。
3. **合并平铺**：在 exe 同级新建 `runtime\images\`，把上面下载的所有文件**直接放进这一层目录**（不要放进 `通用镜像` 或 `TeXLive20XX` 子文件夹）。以只下载 2026 为例，本地结构如下：
   ```
   AyakaLauncher_Release_x64.exe
   runtime\
   └─ images\
      ├─ git-bridge.tar.gz            + git-bridge.sha256
      ├─ mongo-8.0.tar.gz             + mongo-8.0.sha256
      ├─ redis-7.tar.gz               + redis-7.sha256
      ├─ images-manifest.json
      └─ sharelatex-server-pro-tex2026.tar.gz + sharelatex-server-pro-tex2026.sha256
   ```
4. **与变体选择对应**：启动器部署时只加载当前选中的 Overleaf 变体包，多下的未选中年份会自动跳过；部署前确认「镜像」页的变体年份与 `runtime\images\` 里已有的 `sharelatex-server-pro-tex20XX.tar.gz` 一致（选 2026 时无需改动默认设置）。

**注意事项**：

- **网盘暂不含「高中版（精简）」镜像包**：网盘目前没有 `sharelatex-server-pro-hs.tar.gz`。若选中「高中版（精简）」而本地没有该包，「开始部署」会报错提示缺少变体镜像包，改选已下载的年份变体即可；确需高中版时可用 `pwsh tools\runtime\build-images.ps1 -Variant hs` 自行构建后放入 `runtime\images\`。
- **`.sha256` 与 `.tar.gz` 成对平铺**：加载每个镜像前会自动核对同名 `.sha256`（将 `.tar.gz` 后缀替换为 `.sha256` 命名），校验不一致会拒绝加载。
- 运行时镜像已**不再与启动器版本目录绑定**：更新启动器后一般沿用现有 `runtime\images\` 即可，除非需要新镜像特性再补下对应包并重启服务（数据卷保留）。

### 备用下载：主程序（网盘）

GitHub Releases 是主程序的**主渠道**；GitHub 下载不便时，可从**百度网盘**（与运行时镜像同一个分享，提取码 `Lkmd`）获取主程序备用文件 `AyakaLauncher_Release_x64.exe` / `AyakaLauncher_Release_arm64.exe`：

[Ayaka-Leaf-PCL —— 百度网盘分享](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd)
> 📁 **存放位置**：主程序备用文件放在分享根目录 `Ayaka-Leaf-PCL/Launcher/` 下（已不再按启动器版本分子文件夹）。**以该目录实际文件为准**——若 `Launcher/` 为空或尚未上传当前版本，请直接使用 GitHub Releases 下载主程序，再按上方「主下载源（网盘）」从 `runtimes/` 取镜像即可（主程序与网盘运行时镜像之间不再要求同版本目录对应）。

</details>

<details>
<summary><strong>系统兼容性与首次部署自检</strong></summary>

| 操作系统 | 支持情况 | 环境要求 |
|---|---|---|
| Windows 10 21H2+ / Windows 11 (x64 / ARM64) | ✅ 完整支持 | [.NET 10 Desktop Runtime](https://get.dot.net/10)（架构与主程序一致）+ WSL 3.0+ |
| Windows 10 1809 - 21H2 | ⚠️ 需手动升级 WSL 至 3.0+ | 同上 |
| Windows 7 / 8 / 8.1 | ❌ 不支持 | / |
| macOS / Linux | ❌ 不支持 | WPF、WebView2 与 WSLC 容器均为 Windows 专属 |

在「服务」页依次操作：
- 首次使用在右侧「部署内嵌运行时」卡片点击「**开始部署**」（自动加载镜像、初始化 MongoDB 副本集；若环境未就绪会自动跳转「环境自检」页，一键修复后回来继续部署。若下载的不是 2026 年度主镜像，先在「镜像」页把运行时镜像变体切到对应年份再点部署）
- 点击左侧「**启动 Ayakaleaf**」（实时显示启动进度，服务就绪自动探测）
- 状态变为「运行中」后点击「**打开工作台**」（内嵌 WebView2）或「**在浏览器中打开**」（系统默认浏览器免登，30 天保持登录）——两者都会先验证会话并在过期时自动重新登录一次，直达项目列表（默认端口 `8080`，启用本地 https 时走 https，端口可配置）

> ⚠️ `runtime\` 是容器镜像运行时，必须与 exe 保持**同级、不可拆分或改名**。exe 本身不含镜像，缺少 `runtime\images\` 时无法部署服务。

</details>

<a id="remote-collab"></a>

## 加入协作

<a id="collab-lite"></a>

1. **房主发邀请码**。启动服务，进入「协作 → 我是房主」，点击「开启协作」，私下把邀请码发给队友。
2. **队友加入**。完整解压 Rust 轻量端，保留 `easytier\` 文件夹，运行 `collab-lite.exe`。粘贴邀请码，点击「加入协作」。连接成功后点击「打开协作页面」。

使用完整启动器的队友可以直接在右侧「我是队友」中填写邀请码和显示名。

![完整启动器的协作页，左侧由房主开启协作，右侧供队友填写邀请码和显示名](.github/readme/collaboration.png)

**轻量端更新**　从 1.4.0 起，Rust 和 PowerShell 版启动时会从启动器的 GitHub Releases 稳定通道检查更新。断开协作后，点击标题栏的「更新至 …」即可校验、安装并重启。更新保留设备标识和配对账号。旧版首次升级需手动下载对应的 ZIP。

**协作宏包管理**　房主更新启动器、重启服务并开启协作后，通过轻量端或完整启动器加入的在线队友，可在房主直接授予编辑权限的项目中点击编辑器顶栏的「宏包管理」。安装和卸载会影响房主服务中的所有项目。房主可在「协作 → 我是房主 → 查看宏包操作记录」查看账号、项目、时间、操作和结果，记录保存在 `data/ayakaleaf/collab-packages.log`。

<a id="share-project"></a>

**队友登录后只看到「Welcome to Ayakaleaf」？** 邀请码让队友连上房主的服务。要打开已有项目，还需要房主发送项目邀请。

1. **房主**在「协作 → 网络成员与协作邮箱」中核对队友邮箱，点击「复制邮箱」。服务端会在协作账号登录成功后通知房主。无法关联到网络成员的邮箱单独列出，标注为「本次协作已登录，在线状态未知」。
2. **房主**打开目标项目，点击「共享」（Share），粘贴邮箱，按需选择查看或编辑权限，发送邀请。
3. **队友**刷新项目列表并接受邀请，打开共享项目。

只读成员可以在线预览 PDF。下载编译后的 PDF、导出源码 ZIP（含便携 ZIP）和下载编译产物 ZIP 需要项目编辑权限。批量导出时，任一项目缺少编辑权限都会拒绝整次导出。该限制适用于站内下载接口，浏览器仍可保存预览时已接收的数据。

<details>
<summary><strong>找不到队友邮箱，或轻量端配对失败</strong></summary>

房主更新启动器后，请重新启动 Ayakaleaf 服务再开启协作。若未收到登录通知，队友可在轻量端的「协作账号」中复制邮箱发给房主。协作网络内的其他成员也能看到主机名携带的邮箱标识。

同一房主换邀请码后，请在原客户端目录中使用原显示名加入。核对提示中的旧邀请码前四位，确认房主相同后再复用原账号。不同房主请跳过，以免发送旧密码。旧版客户端曾在新码下保存错误密码时，点击「重试配对」可重新选择原账号。

[v2.2.12 的发布附件](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/tag/v2.2.12)提供 Rust 轻量端 `1.4.0`，支持 x64 和 ARM64。轻量端独立编号，下载时请核对发布页和系统架构。

**两个版本怎么选**

| 版本 | 启动方式 | 运行要求 | 界面与特点 | 安装包名（附 `.sha256`） |
|---|---|---|---|---|
| 标准版（PowerShell） | 完整解压后双击 `CollabLite.bat`（保持 `easytier\` 子目录与 bat 同级，勿单独拷出 bat） | Windows 自带 PowerShell 5.1 + WinForms，零额外运行时 | 圆角卡片与按钮、圆角语言下拉菜单；密码切换窗口或复制后自动再次隐藏 | `AyakaCollabLite_<版本>_x64.zip` / `_arm64.zip` |
| Rust 版 | 完整解压后双击 `collab-lite.exe`（保持 `easytier\` 子目录与 exe 同级） | 原生可执行文件（egui 界面），无需 .NET 或 PowerShell | 体积小巧、启动直接；已修复「重试配对」未重新进入配对流程的问题 | `AyakaCollabLite-Rust_<版本>_x64.zip` / `_arm64.zip` |

两版均提供 x64 和 arm64 包，**务必完整解压**后再运行，无需安装完整启动器。

**使用流程**

1. 粘贴房主邀请码，选填显示名（留空默认 `guest`），点击「加入协作」。程序自动组网、寻找房主并建立端口转发，随后自动创建协作账号并配对登录。
2. 连接成功后在下拉列表中选择房主已启用的界面语言，点击「打开协作页面」——配对成功后浏览器即以登录态直达项目列表（打开前会验证会话有效性）。需要手动登录时，可分别复制邮箱和密码（密码默认隐藏）。
3. 配对失败时，展开「连接日志」查看原因，点击「重试配对」。修改显示名后重试可能会重新组网。
4. 会话过期时可断开后重新加入，也可复制邮箱密码在浏览器手动登录。
5. 登录后找不到房主的项目？请按[共享已有项目](#share-project)接受邀请。

**安全细节**

- 密码默认隐藏（标准版在切换窗口或复制密码后也会自动恢复隐藏）。
- 连接日志不再显示完整邀请码，截图或分享日志时更不容易泄露网络密钥。

**与完整启动器互用**

与完整启动器的协作功能互相兼容：房主用完整启动器「开启协作」，队友任选完整启动器「加入协作」或任一轻量客户端加入，组网参数与协作账号规则一致（同一台机器重复加入同一邀请码复用同一账号，凭据经 DPAPI 加密保存在本地 `collab-accounts` 目录）。

</details>

<details>
<summary><strong>完整启动器组网、隐私设置与中继节点</strong></summary>

异地队友无需公网 IP 或端口映射，凭邀请码即可加入你的 Overleaf 服务一起协作。虚拟网络基于 [EasyTier](https://github.com/EasyTier/EasyTier)（Apache-2.0）；首次使用时自动从官方发布渠道下载协作组件，无需手动安装。「协作」页将「我是房主」与「我是队友」两个入口并排展示，进入连接后自动切换为对应的进度与转发面板。

**房主**

1. 在「服务」页启动服务后进入「协作」页，在「我是房主」栏点击「开启协作」
2. 点击「复制邀请码」，把生成的邀请码（格式 `A/XXXX-XXXX-XXXX-XXXX`）发给队友
3. 等待队友加入；页面上方「网络成员」区实时显示连接状态，成员列表自动刷新，逐个显示各成员的连接方式（直连 / 中继）与延迟
4. 队友加入后会自动创建协作账号（在「账户中心」带「协作」标记、显示队友的显示名），可像普通账号一样停用、重置密码或删除

**队友**

1. 打开本启动器进入「协作」页，在「我是队友」栏粘贴邀请码（直接粘贴包含邀请码的整段文本也可以，会自动识别其中生效的邀请码），可选填写显示名（默认本机用户名，用于生成协作账号），点击「加入协作」
2. 加入过程全自动：连接公共节点 → 寻找房主 → 按房主启用的界面语言逐个建立本地端口转发（本地沿用房主同端口号，被占用时自动改用空闲端口）
3. 加入成功后页面切换为转发区并列出各语言的访问地址（如 `简体中文：http://localhost:8081`）；点击「打开工作台」进入房主的服务（可在房主已启用的界面语言之间切换），也可以直接用浏览器打开列出的地址
4. 协作账号自动配对：加入后启动器自动创建协作账号并完成登录（免注册，严格校验登录跳转至项目列表并拿到有效会话 Cookie 才算成功），「打开工作台」即以登录态进入，可与房主实时协同编辑；同一邀请码重复加入会复用同一账号，不会重复开户。配对失败时转发仍可用，页面会给出中文原因并可点击「重试配对」一键重试

**双方通用**

- 协作会话切页不中断；「停止协作」随时可断开，启动器退出时自动清理网络组件
- 房主停止协作后，所有队友立即失去访问
- 若长时间停留在「正在连接公共节点…」，通常是网络受限打不通内置节点，可配置自定义中继节点（见下）

**隐私与安全**

- 流量端到端加密，公共中转节点只转发密文、无法解密内容；能直连时优先 P2P 直连，中继仅作兜底
- 房主侧白名单仅开放 Overleaf 服务端口，本机其他端口对队友不可达
- 邀请码即网络密钥（16 位、含校验位防输错），请勿公开分享；若有泄露，房主停止协作后重新「开启协作」会生成新邀请码，旧邀请码随之作废
- 支持「隐藏 IP」（双方互不可见虚拟 IP）、「仅直连」（禁用中继兜底）等高级选项（`AyakaleafCollab*` 配置项）

**网络节点**

默认自动连接 5 个社区公共中转节点；网络受限时可配置自定义节点（`tcp://` / `udp://` / `wss://` / `https://` 格式，多个以逗号分隔，追加在内置节点之后）。

</details>

<details>
<summary><strong>团队协作（局域网共享）</strong></summary>

同一局域网的队友用浏览器即可访问你的 Overleaf 服务、注册账号（取决于注册策略）并实时协同编辑。

**房主（你）**

1. 在「服务」页启动服务
2. 在「服务」页右侧「网络与协作」卡片勾选「允许局域网访问」，卡片随即显示「默认地址」（队友访问地址，如 `http://192.168.1.100:8080`；启用简体中文界面时会一并显示简体中文端口地址）
3. 重启服务使开关生效（该开关修改后需重启服务；队友注册权限请在「设置 → 注册与安全」中设置，若希望队友自助注册请确认注册策略为「开放」）
4. 把显示的访问地址发给同一局域网的队友

**队友**

1. 在同一局域网的任意设备（电脑 / 平板 / 手机均可）用浏览器打开房主分享的地址
2. 首次访问点击注册创建账号（或登录已有账号）
3. 之后即可创建 / 加入项目，与房主及其他队友实时协同编辑

**说明**

- 地址取房主电脑的局域网 IP，网络切换（Wi-Fi ↔ 热点等）后自动刷新；已自动排除 VPN / TUN 虚拟网卡（Mihomo / Clash 等），不会误显示代理网卡 IP
- 关闭开关并重启服务后，服务恢复为仅本机可访问
- 队友共享房主的服务与项目空间，人数上限取决于房主电脑性能

</details>

<a id="project-export"></a>

## 下载 PDF 与导出项目 ZIP

**下载 PDF**：编译成功后，点击预览区的下载按钮，或在编辑器中选择「文件 → 下载 → 下载 PDF」。

**导出源码 ZIP**：在项目列表点击下载，或在编辑器中选择「文件 → 下载 → 下载源代码 (.zip)」。单个项目默认导出为 `项目名-portable.zip`，工作台和外部浏览器均支持。批量下载、历史版本、本地同步和 MCP 读写保留原始内容。

<details>
<summary><strong>便携 ZIP 的路径处理、原始下载与本地编译</strong></summary>

- **自动适配引用**：
  - 为可唯一确认的 `\input` / `\includegraphics` 等静态引用补全 `.tex` 或图片扩展名（含子目录相对路径解析）；注释、`verbatim` / `lstlisting` 环境、宏生成的动态路径与自定义 `\graphicspath` 均保持原样不猜测。
  - 非 ASCII（如中文文件名）或长度超过 100 字符的图片路径，自动生成 `ayaka-img-1.png` 形式的短文件名副本供引用替换使用，**原图片文件一并保留**在包内，宏或脚本引用原路径仍可工作。同名多格式、重名歧义时不做猜测。
- **附 `AYAKA-BUILD.txt`**：记录主文件候选（含 `\documentclass` 的文件）、已调整的引用数、短文件名映射，以及未能静态确认、已保留原写法需结合编译日志人工核对的路径清单（若包内已有同名文件则不覆盖）。
- **随时下载原始 ZIP**：导出完成后右下角弹出提示卡片，16 秒内可点击「下载原始 ZIP」获取服务端未改动的原包。若项目过大或无法静态整理（如压缩包超 256MB、源码过大或非 UTF-8 编码等），会自动回退保存原始 ZIP 并给出说明。原服务端项目始终保持不变。
- **正确解压编译**：请**完整解压到较短的目录路径并保留子目录结构**，不要直接在压缩包内双击 `.tex`；将编辑器工作目录设为解压根目录，使用与项目一致的 TeX 引擎与宏包从根目录编译（编译器与宏包环境本地部署和 Overleaf 一致）。
- **升级后生效**：更新启动器后，已打开的项目页面需刷新；通过新版启动器重新点击「在浏览器中打开」或「打开工作台」进入即可加载新版导出脚本。

</details>

<a id="guides"></a>

## 使用指南

从模板新建项目，或导入 Word 和 Markdown。编译后，选中公式即可在 PDF 中查看对应位置，单击 PDF 也能跳回源码。

[本地文件夹同步](#folder-sync) · [AI 接入](#agent-mcp) · [本地开发与打包](#development)

<details>
<summary><strong>模板画廊</strong></summary>

启动器提供三种方式浏览模板，数据同源、自动维护：

![LaTeX 模板画廊可按高校、期刊或模板名称搜索，也可浏览分类](.github/readme/gallery.png)

- **独立画廊窗口**：在「服务」页右侧点击「LaTeX 模板画廊」条目，或在**工作台 / 外部浏览器项目列表顶栏点击「本地画廊」按钮**（工作台内点击直接弹出独立窗口；外部浏览器中点击在新标签页打开网页画廊）。收录 100 个模板条目，分为**高校论文、通用学位论文、教学考试、竞赛报告、期刊投稿**五类，可按分类、学位层次（本科 / 硕士 / 博士 / 通用）、学科 / 出版社 / 版式与获取方式（本地可用 / 按需下载 / 上游下载 / 查看来源）筛选和搜索。其中 **63 套内置源码，3 套按需下载**。画廊打开时无需联网。丽水学院本科、新疆师范大学本科和硕士模板在首次新建或下载时从 GitHub 获取，按固定版本校验并缓存。66 套均可离线预览，可「下载 ZIP」保存到本机，或在服务运行时点击「用此模板新建」一键创建项目（自动设置 pdfLaTeX / XeLaTeX 编译器）并直接在内嵌工作台中打开；其他条目提供上游下载或来源链接。窗口内还可一键进入「工作台画廊」（服务端模板库页）。若 WebView2 初始化失败，窗口会自动提供「保存独立画廊（HTML）」，导出单文件离线画廊用浏览器打开搜索、预览与下载。
- **分享你维护的模板**　画廊已收录 [LaTeX-Templates-Collected](https://github.com/BluesilveEmperor/LaTeX-Templates-Collected) 中的丽水学院本科模板，以及新疆师范大学本科和硕士论文模板。欢迎在 [Issues](https://github.com/BluesilveEmperor/LaTeX-Templates-Collected/issues/new) 推荐你维护的模板，附上项目链接、适用范围、编译方法和使用许可，也可以直接提交 Pull Request。高校模板详情区分画廊自编示例与文档类上游，仓库收录的模板则注明版本和来源。
- **浏览器网页画廊（`/ayaka-gallery/`）**：服务自动在服务端托管只读静态画廊站点并注入顶栏入口，无需打开启动器即可在浏览器里浏览、预览和下载本地模板 ZIP；已登录站点时同样可以直接「用此模板新建」并自动设置编译器。服务启动时以及每次从启动器打开浏览器 / 工作台前都会自动检查并补齐画廊站点与脚本（更新启动器后即使容器未重启，打开一次入口也会自动补齐）。
- **服务端内置模板自动导入**：模板画廊从首次启动服务起自动启用（无手动开关、强制更新或失败重试入口）。服务就绪后会在后台导入 5 个内置模板，已有的同名模板自动跳过；登录站点后在工作台「模板库」（`/templates`）或 Overleaf 新建项目页即可使用。

</details>

<details>
<summary><strong>编辑器联动</strong></summary>

在工作台里用鼠标选中一段公式代码，右侧 PDF 会自动跳到公式渲染位置并高亮，不必再点工具栏的 Sync to PDF：

- 支持 `$…$`、`$$…$$`、`\(…\)`、`\[…\]`，以及 `equation`、`align`、`gather`、`multline`、`split`、`cases`、`matrix` 等 `\begin{}` 环境
- 只对公式选区生效；选中普通文字、复制粘贴不受影响
- 右侧需已成功编译出 PDF 才会触发（未编译时静默跳过，不弹错误提示）
- 高亮框来自 SyncTeX 记录的位置，并经过本地几何消歧与墨迹扫描校正，多行环境、多栏排版下也能框住实际内容

</details>

<a id="folder-sync"></a>

<details>
<summary><strong>本地文件夹同步（双向）</strong></summary>

把 Ayakaleaf 项目与本地文件夹建立双向同步，实现「本地编辑 + Overleaf 编译」混合工作流：

1. 在启动器「服务」页打开「本地同步管理」，选择要绑定的项目
2. 点击绑定按钮，选择本地文件夹（建议空文件夹）并确认
3. 绑定完成后首轮同步自动把项目内容拉到本地；此后双向自动同步：
   - **本地 → 工作台**：本地编辑器（VS Code / TeXstudio / 记事本等）保存文件后自动推送到服务端，已连接的协作者会实时看到更新
   - **工作台 → 本地**：工作台中的修改（含协作者编辑）自动拉回本地文件夹
   - 本地监听为准实时（约 1.5 秒防抖），远端轮询周期 30 秒；服务未启动时自动跳过，服务恢复后自动续传

**冲突规则（绝不静默覆盖）**：同一文件双端都修改且内容不同时，以远端为当前版本落盘，本地修改保存为冲突副本 `名称.conflict-YYYYMMDD-HHMMSS.扩展名`，并弹出明确提示——双方版本都保留，由你决定保留哪份。

- **冲突与活动** 在绑定行打开。启动器保留最近 500 条本机记录。文本冲突可以对照共同版本、本地副本和协作版本，逐段选择、保存草稿或试编译 PDF。没有共同原文时，需手工核对全文。合并时若队友又保存了修改，请重新对照。原始副本在处理后仍保留。
- **同步活动** 在项目编辑器工具栏打开。项目成员可以查看已提交的变更及历史作者。只读成员可以对照文本，在当前浏览器标签页保存草稿。编辑成员提交时服务端会重新核对权限和文档版本。
- 房主使用新版启动器重启服务后，刷新编辑器即可使用。草稿、共同版本和本机记录保存在 %LOCALAPPDATA%\Ayakaleaf\Sync，解除绑定后仍保留。试编译使用本机临时编译目录，不更新协作项目。

**绑定管理**：管理窗口内可对每个绑定执行「立即同步」「暂停 / 恢复」「打开文件夹」「解除绑定」；解除绑定只停止自动同步，本地文件与清单均保留。绑定配置随启动器持久化，重启后自动恢复监听。

**v1 范围限制**（后续版本演进）：

- 删除 / 重命名不自动传播：本地删除的文件远端保留，远端删除的文件本地保留
- 已存在二进制文件（如图片）的修改不支持推送（请在工作台内替换），新增二进制文件可正常上传
- 编译产物与临时文件（`.aux` / `.log` / `.synctex.gz` 等）自动排除，不会同步到工作台

</details>

<a id="agent-mcp"></a>

<details>
<summary><strong>AI Agent 接入（MCP）</strong></summary>

把本地 Ayakaleaf 暴露给本机 AI 编码助手。仅凭启动器本机 MCP **一个连接**（配置中只有一个名为 `ayakaleaf` 的 MCP 服务器，不含 Overleaf 个人访问令牌），agent 即可部署、启停和检查服务与日志，并在工作台内列出项目、读取 / 局部修改 / 整文件写入源码、上传二进制附件和触发编译：

1. 进入「设置 → AI 接入 (MCP)」（左侧「Ayakaleaf 功能」分组）：在「本机 MCP 服务」卡片勾选「**启用服务**」（默认监听端口 `8090`，仅监听 `127.0.0.1` 回环地址，端点为 `http://127.0.0.1:8090/mcp`，Bearer 令牌鉴权；点「复制地址」可复制端点 URL）
2. 启动服务后点击「刷新项目」，在「默认项目」下拉框选择**默认项目**（项目工具的 `project_id` 可省略，缺省作用于该项目；也可选「每次指定项目」，要求每次调用显式传入项目 ID）
3. 在「客户端配置」卡片的「客户端」下拉框选择你的客户端（`ChatGPT Codex` / `Claude Code` / `DevEco Code` / `ZCode` / `WorkBuddy` / `Antigravity` / `通用 JSON`），点击「**复制配置**」，粘贴或合并到对应位置（**复制后页面会自动重新隐藏令牌明文**）

   ![AI 接入设置中的本机 MCP 服务、默认项目和客户端配置](.github/readme/mcp.png)

4. 重启客户端（Claude Code 为终端执行命令）。agent 连接后先调用一次 `overleaf_context`，即可获得服务状态、默认项目、文件树概要与上手说明
5. 典型编辑闭环：`overleaf_list_files → overleaf_read_file → overleaf_edit_file（局部修改，推荐）或 overleaf_write_file（整文件重写 / 新建）→ overleaf_compile`；图片 / PDF 等二进制文件用 `overleaf_upload_file` 从本机绝对路径上传

**各客户端复制格式与放置位置**：

| 客户端选项 | 复制内容格式 | 放置 / 使用方式 |
|---|---|---|
| `Claude Code` | 一条 `claude mcp add --transport http ayakaleaf … --header "Authorization: Bearer …"` 命令 | 在终端直接执行该命令（不是 JSON 文件） |
| `ChatGPT Codex` | TOML 节 `[mcp_servers.ayakaleaf]` | 追加到 `%USERPROFILE%\.codex\config.toml` |
| `ZCode` | 含 `features.mcp: true` 与 `mcp.servers` 的 JSON | 合并到 `%USERPROFILE%\.zcode\cli\config.json`（或项目根目录 `zcode.json`） |
| `DevEco Code` | `{"mcp": {"ayakaleaf": …}}` | 合并到 `deveco.json` 的 `mcp` 节点 |
| `WorkBuddy` | `{"mcpServers": {"ayakaleaf": …}}` | 合并到 `%USERPROFILE%\.workbuddy\mcp.json` 的 `mcpServers` |
| `Antigravity` | `mcpServers` JSON | 合并到项目级 `.agent/mcp_config.json` |
| `通用 JSON` | `mcpServers` JSON | 任何支持 `mcpServers` 的 HTTP MCP 客户端（Cursor 等） |

**工具与行为说明**：

- **服务管理工具**：`ayakaleaf_status`（状态）、`ayakaleaf_deploy`（部署）、`ayakaleaf_start`（启动）、`ayakaleaf_stop`（停止）、`ayakaleaf_logs`（查看日志）。
- **项目与文件工具**：`overleaf_context`、`overleaf_list_projects`、`overleaf_mcp_endpoint`、`overleaf_list_files`、`overleaf_read_file`，以及：
  - `overleaf_edit_file`（**局部修改推荐工具**）：一次可提交多条查找替换补丁，全部匹配才写入（全或无），写后自动读回校验；若文件已被协作者改动导致补丁失配，会明确提示重新读取且本次不写入任何变更
  - `overleaf_write_file`：整文件替换或新建，为「最后写入者胜」语义；**拒绝覆盖已存在的二进制文件**，避免文本写入损坏图片
  - `overleaf_upload_file`：从本机绝对路径上传二进制文件（图片 / PDF 等）；**同名文件已存在会被拒绝**——如需替换图片，请先在工作台删除旧文件后重新上传，或上传到新路径；文本类文件（`.tex` / `.bib` / `.md` 等）请用 `overleaf_write_file` 走编辑器同通道
  - `overleaf_compile`：触发编译并返回日志尾部，可通过参数选择同时返回生成的 PDF 本机路径
- 文件读写与编译全部经本机 MCP 单连接完成，**无需 Git-Bridge、无需个人访问令牌、无需本地克隆或 git 操作**。写入与编辑器保存同通道，工作台与在线协作者数秒内实时可见。不提供删除工具（删除 / 重命名请在工作台操作）。如需 git 操作请在「设置 → Git 同步」中启用 Git-Bridge；如需评论、项目设置等 Overleaf 原生功能，可另行连接 Overleaf 自带的 MCP
- 访问令牌默认掩码显示（可点「显示」查看），点「重新生成」可重置令牌——**重置后所有客户端都需要重新复制配置**；MCP 服务随启动器运行，关闭启动器即停止
- 所有端点仅本机可达（回环地址），令牌明文只应粘贴到你自己的客户端配置，请勿分享或提交到版本库
- ChatGPT 网页端连接器要求公网 HTTPS，本机回环地址不适用（Codex CLI / IDE 可直接使用上方 TOML 配置）

</details>

<details>
<summary><strong>全部功能与设置</strong></summary>

### 工作台与编辑体验

- **工作台与浏览器免登** —— 「打开工作台」（内嵌 WebView2）与「在浏览器中打开」均自动开户并先验证会话可访问项目列表，会话过期自动重新登录一次；浏览器经本机一次性令牌跳板注入 30 天 localhost 会话 Cookie 直达项目列表，全程免手动输入账号密码
- **公式联动** —— 左侧选中 LaTeX 公式代码，右侧 PDF 自动高亮对应位置并滚动定位（复用 Overleaf 自带 SyncTeX）
- **PDF 反向同步** —— 在 PDF 上单击任意位置，编辑器自动跳到对应源码行并闪烁高亮（反向 SyncTeX 定位）；跨文件定位失败时自动回退官方双击流程
- **错误汉化** —— 编译错误日志附中文解释（点错误跳源码行的官方交互保留）；Word / Markdown 导入失败同样给出中文原因
- **符号面板拓展** —— 内置符号面板拓展为 LaTeX-Workshop 全量符号集：10 个中文分类、760+ 符号（在 Overleaf 原生符号之上合并增量），支持按名称 / 关键字 / Unicode 搜索，服务启动时自动生效，无需手动操作
- **文档导入（Pandoc）** —— 镜像内置 Pandoc 3.x，在 Overleaf 容器内直接调用 pandoc 转换（无需独立沙箱容器），工作台直接导入 Word / Markdown 文档；导入失败给出中文原因提示，超大文档自动拦截；「设置 → 文档与文献」页实时显示 Pandoc 可用状态与版本号（如不可用会提示更新运行时镜像）
- **浏览器预览与下载** —— PDF 预览支持分段加载。下载编译后的 PDF 或项目 ZIP 时，浏览器先检查文件内容，再保存到本地。

### 模板、导出与文件同步

- **模板画廊** —— 收录 100 个模板条目（高校论文 / 通用学位论文 / 教学考试 / 竞赛报告 / 期刊投稿），其中 63 套内置源码、3 套按需获取并缓存，66 套均可离线预览，支持下载 ZIP 或一键新建项目并自动设置编译器；支持独立画廊窗口、工作台与浏览器顶栏「本地画廊」入口与 `/ayaka-gallery/` 网页画廊；服务就绪后自动后台导入 5 个内置模板（跳过同名项），无需手动开关或重试，详见「模板画廊」章节
- **便携项目导出** —— 在浏览器或工作台的项目列表 / 编辑器下载单个项目时，默认整理为便携 ZIP：补全可唯一确认的源码与图片扩展名、为不便跨平台的图片路径生成短文件名副本（保留原文件），并附 `AYAKA-BUILD.txt` 编译说明；可随时改下原始 ZIP，[查看导出步骤](#project-export)
- **大文件上传** —— 服务端已配置 `MAX_UPLOAD_SIZE=10240`，nginx 与 Web 端上传上限均为 10GB（覆盖镜像默认的 50MB 限制），可直接上传大型项目 ZIP 与大体积附件
- **本地文件夹同步** —— 项目与本地文件夹双向自动同步：本地编辑器保存自动推送、工作台修改自动拉回；同一文件双端都改过时双方版本均保留（冲突副本 + 显式提示），绝不静默覆盖

### 团队协作与远程组网

- **局域网共享（团队协作）** —— 服务页「网络与协作」卡片实时显示「默认地址」（队友访问地址），同一局域网的队友用浏览器即可访问、注册账号并实时协同编辑；网络切换后地址自动刷新，自动排除 VPN / TUN 虚拟网卡（Mihomo / Clash 等），详见「团队协作」章节
- **远程协作** —— 基于 EasyTier 的异地组网：「协作」页将房主与队友入口并排展示，房主一键生成邀请码开放本机 Overleaf 服务，异地队友输码自动加入虚拟网络并转发端口，自动开户配对免注册（完整启动器零输入登录，同一邀请码重复加入复用账号），无需公网 IP 或端口映射，详见「远程协作」章节
- **轻量协作客户端** —— AyakaCollabLite（≤ 50MB、免安装、零额外运行时依赖）分标准版与 Rust 版，均支持选择协作语言、配对后自动登录直达项目列表、密码默认隐藏与日志脱敏邀请码；标准版为圆角界面，异地队友无需完整启动器即可加入协作，详见「轻量协作客户端」章节

### 服务部署与运行时管理

- **服务台** —— 右侧「开始部署」一键部署内嵌运行时，左侧「启动 Ayakaleaf」/「停止服务」一键启停并实时显示启动进度（状态轮询期间首次点击也立即生效）；服务栈为 MongoDB 8.0 + Redis 7 + Overleaf（启用 Git-Bridge 时另含 git-bridge 容器），自动初始化 MongoDB 副本集并探测就绪；仍有工作台、画廊或同步窗口打开时关闭主窗口改为隐藏而非退出，磁盘维护等操作进行中阻止退出
- **容器运行时** —— 基于 Windows WSL 3.0+ 内置容器能力（WSLC），**无需 Docker Desktop**，数据卷为独立 vhd 文件
- **首启环境引导** —— 环境自检页列出 WSL / wslc / .NET 三项运行环境状态，缺失项提供一键修复指引；启动或部署检测到环境未就绪时自动跳转该页
- **服务状态页** —— 容器运行状态、资源占用、编译任务、磁盘占用与最近日志一页可见，支持一键重启服务与磁盘维护
- **镜像变体** —— Overleaf 主镜像按 TeX Live 年度版本区分：2026（默认，约 3.5GB，精选宏包集）、2025 约 3.3GB / 2024 约 3.2GB / 2023 约 3.2GB / 2022 约 3.0GB（供依赖旧版宏包行为的文档使用），另附「高中版」精简镜像（约 1.7GB，覆盖高中九科与技术选考排版）
- **镜像管理** —— 内置镜像 tar.gz（`runtime/images`，多变体主镜像 + 清单），部署时按所选变体自动加载并跳过已安装镜像，重复加载幂等；顶部「镜像」页支持切换变体、查看当前镜像、导入 `.tar` / `.tar.gz` / `.tgz` 镜像包、删除镜像，以及将「核对离线包」与「回收离线包」分离的两步离线包管理
- **镜像版本管理** —— 镜像页显示当前使用镜像与版本；导入新版本镜像包后重启服务，自动以新镜像重建容器（数据卷跨版本保留）；自定义镜像覆盖位于「设置 → 资源与磁盘 → 高级」
- **宏包管理**　启动服务后，在「已安装」中离线查找容器内的宏包，或切换到「可安装」「全部宏包」查询在线包库。支持按包名、描述和文件名搜索，例如输入 `tikz.sty` 可找到 `pgf`。被依赖的宏包不可单独卸载。新版会将通过面板补装的包名记录在启动器目录的 `data/ayakaleaf/tex-packages.txt`，服务启动后自动尝试补装缺失项，主动卸载会移除记录。在线补装需要匹配 TeX Live 年份的包库。

### 账户、安全与备份

- **本地用户系统** —— 注册 / 登录 / 多用户切换（SQLite + PBKDF2），每用户独立数据目录，启动登录门禁
- **管理员与账号联动** —— 首个本地用户自动开通服务端管理员；账户中心直达管理面板、一键重置 Ayakaleaf 密码；删除本地用户时同步清理服务端账号
- **服务端账号管理** —— 服务页「账号管理」列出服务端全部账号：搜索 / 停用 / 恢复 / 重置密码 / 授予或撤销管理员；协作账号带「协作」标记并显示队友显示名

  ![账号管理页的筛选框与管理请求被拒绝时的 HTTP 302 提示](.github/readme/accounts.png)

- **账号数据隔离** —— 账号库、凭据与用户数据全部随启动器目录存放，整个目录拷走即成便携版，多个副本互不串号
- **本地 https 证书导出** —— 本地服务启用 https 访问并自动生成仅限 localhost 的本机专属叶证书（非 CA，不能为其他网站签发证书，并自动清理旧版根 CA）加入当前用户受信任根；「设置 → 注册与安全」（左侧「Ayakaleaf 功能」分组）的「本机 HTTPS 证书」卡片可一键导出证书安装包（同一证书 + 安装 / 卸载脚本 zip），供本机其他浏览器、工具或账户安装
- **备份恢复** —— 数据卷即 vhd 文件，顶部「备份」页一键快照 / 恢复
- **全量备份** —— 全部数据卷 + 账号凭据 + 本地用户库 + 启动器配置一键打包为单个 zip，一键恢复

### 高级设置、个性化与更新

![个性化设置中的主题、浅色与深色配色和字体](.github/readme/appearance.png)

- **Pro 功能对齐（六页设置）** —— 「设置」左侧「Ayakaleaf 功能」分组拆为六个子页：**文档与文献**（Pandoc 文档导入、Zotero / Mendeley 文献引用，文献服务并排显示）、**AI 接入 (MCP)**（本机 MCP 服务与客户端配置）、**Git 同步**（Git-Bridge 的 git 操作 + MCP Server、GitHub / GitLab / Gitea 双向同步）、**注册与安全**（注册策略：开放 / 域名白名单 / 关闭、reCAPTCHA、泄露密码检查、本机 HTTPS 证书导出）、**品牌与语言**（站点名称 / 导航标题 / 页眉图片、界面语言）、**资源与磁盘**（内存 / CPU 限制、磁盘维护、镜像覆盖与 SSO 等高级环境变量透传）。Git 平台与 reCAPTCHA 等子选项按需展开，密钥默认以密码框隐藏、失焦保存

  ![文档与文献设置中的 Pandoc 状态和 Zotero、Mendeley 配置](.github/readme/documents.png)

- **多语言界面** —— 镜像内置 18 种界面语言按需启用（英语固定主端口，其余语言依次 +1；启用项在「设置 → 品牌与语言」配置）。编辑器内（工作台 WebView2 与外部浏览器均支持）可通过「文件 → 设置 → 拼写和语言」面板末尾新增的「界面语言」下拉项切换（跳转到目标语言端口同路径，工作台内同步持久化偏好）；项目列表等非编辑器页面可用页脚语言选择器
- **主题色** —— 天空蓝、龙猫蓝、死机蓝、篝火橙（Campfire 标志色 #E2680C）四款内置主题色随选随切，浅色 / 深色模式均适配
- **本地版精简与稳定性** —— 移除遥测、视频联动背景、自定义主页与 MC 游戏目录切换等本地服务用不到的功能；无法加载的损坏系统字体自动跳过并写入调试日志，避免字体选择报错弹窗打断操作；反馈页与错误报告均指向本仓库 `Ayaka-Leaf-PCL` 的 Issues（不再拉取上游 PCL issues）
- **在线更新** —— 基于 GitHub Releases 的自动更新通道：启动时按设置检查新版本，下载后 SHA256 校验并自动替换程序文件，设置中可关闭；详见「在线更新」章节

</details>

## 维护与开发

<details>
<summary><strong>在线更新与磁盘维护</strong></summary>

### 在线更新

从 2.1.0 起内置基于 GitHub Releases 的在线更新通道：

- **通道行为**：启动时按「设置 → 软件更新」（「设置」左侧「启动器」分组）「更新方式」下拉框中选择的模式检查新版本（自动下载并安装 / 自动下载并提示更新 / 仅提示有新版本 / 不自动检查），下载完成后进行 SHA256 校验，再自动替换程序文件；也可在该页点击「检查更新」手动触发
- **总开关**：取消勾选「启用更新通道」后，启动器完全不检查、不下载更新
- **下载加速**：优先经 ghfast.top / gh-proxy.com 加速下载，加速站点不可用时自动回退直连
- **独立版本线**：版本号为本项目独立维护，与上游 PCL2-CE 的版本号无关
- **存量版本**：2.0.0 及之前的版本未启用更新通道，需手动下载一次新版 exe 替换，此后即可在线更新；已有账号数据与配置不受升级影响

### 磁盘维护

在「服务 → 服务状态 → 磁盘占用」（服务页右侧点击「服务状态」卡片）检查 WSLC 存储盘和各数据卷。**磁盘文件**显示 Windows 上的 VHDX 大小，**卷内已用**来自 Linux 文件系统。两者差额包含元数据和对齐开销，实际回收量以压缩结果为准。离线包单独计量。进入页面或手动刷新时才会扫描目录。

- **清理缓存**前先保存项目。运行中选择「停止并清理」会中断编译和协作，执行后需手动启动。仅在会话内所有容器都已停止时清理。默认处理 24 小时未改动的编译工作目录和资源缓存，以及 30 分钟前的旧版编译输出。保留每个项目与用户组合的最新输出，不清理项目源文件、历史、数据库、证书和日志。下次编译可能稍慢。
- **设置 → 资源与磁盘 → 磁盘维护**（「设置」左侧「Ayakaleaf 功能」分组下的「资源与磁盘」页）可修改清理时限、开启停止后自动清理（默认关闭）或关闭停止后压缩（默认开启）。设置只影响启动器，Overleaf 仍会自行清理缓存。虚拟磁盘合计达到 20 GiB 或所在盘可用空间低于 5 GiB 时提醒，提醒值设为 0 可关闭。

  ![资源与磁盘设置中的内存和 CPU 上限、自动压缩及编译缓存保留时间](.github/readme/disk.png)

- **压缩虚拟磁盘**会先尝试 TRIM，再释放 WSLC 会话并调用 Windows DiskPart。需要管理员授权。取消授权后，已释放的卷内空间仍可复用。
- **迁移存储位置**前，请先备份并关闭其他 WSLC 工具。停止所有容器后选另一块本地 NTFS 盘上的私有目录。迁移会复制整个默认会话（含其他已停止的容器），核对 SHA256 和镜像、容器、卷清单，并更新当前 Windows 用户的 [WSLC 存储路径](https://learn.microsoft.com/en-us/windows/wsl/wsl-container-settings)。原目录保留作备份，确认新位置的项目和备份可用前请保留原件。启用后新数据写入新位置，两份数据不会同步。
- **离线镜像包（核对与回收分离）**：在顶部「镜像 → 离线镜像包」点击「核对离线包」只核对本地离线包与已加载镜像的完整 ID，**不移动或删除任何文件**；匹配后才会列出文件清单并显示「回收离线包…」按钮。点击回收会弹出确认框，列出包数量、总体积、文件所在目录和全部文件名，点「移入回收站」确认后才执行（清空回收站后才真正释放空间）。开发目录的 `runtime` 可能通过联接共享，弹窗会提醒该目录可能被多个启动器共用，操作会影响所有副本。回收后已加载的镜像和运行中的服务不受影响；若之后镜像丢失或缺失，「服务」页会自动重新显示「内嵌运行时镜像缺失」卡片，补回离线包后点「重新部署」即可从 `runtime\images` 补齐缺失镜像（跳过已加载的内置标签，保留项目数据卷）。更新同名标签请用同页「导入镜像」（支持 `.tar` / `.tar.gz` / `.tgz`），再重启服务重建容器。

</details>

<details>
<summary><strong>功能限制</strong></summary>

- **邮件不可用**：本地实例未配置 SMTP，确认邮件 / 密码找回邮件无法发送（注册已自动跳过邮箱确认）；注册策略选「域名白名单」时激活邮件同样无法送达，请知悉后再选用
- **OAuth 回调可达性**：GitHub / GitLab / Gitea / Zotero / Mendeley 授权回调要求访问者能访问站点地址；局域网模式使用本机 IP，公网不可达时授权可能失败
- **凭据安全**：AI 密钥、OAuth Client Secret 等敏感配置保存在本机加密配置源中，容器重建指纹仅取 SHA256 哈希，不写日志

</details>

<details>
<summary><strong>内嵌运行时（runtime）</strong></summary>

`runtime\images\` 存放 WSLC 容器镜像包，部署时由应用自动加载（幂等，重复加载无副作用），结构如下：

```
AyakaLauncher.exe
runtime\
└─ images\
   ├─ sharelatex-server-pro-tex2026.tar.gz # Overleaf 完整版镜像（TeX Live 2026，约 3.5GB，内置 Pandoc 3.x + 精选完整宏包集）
   ├─ sharelatex-server-pro-hs.tar.gz    # Overleaf「高中版」精简镜像（约 1.7GB，高中九科 + 技术选考宏包保留集）
   ├─ sharelatex-server-pro-tex2025.tar.gz # Overleaf 完整版年度变体（TeX Live 2025，约 3.3GB）
   ├─ sharelatex-server-pro-tex2024.tar.gz # Overleaf 完整版年度变体（TeX Live 2024，约 3.2GB）
   ├─ sharelatex-server-pro-tex2023.tar.gz # Overleaf 完整版年度变体（TeX Live 2023，约 3.2GB）
   ├─ sharelatex-server-pro-tex2022.tar.gz # Overleaf 完整版年度变体（TeX Live 2022，约 3.0GB）
   ├─ git-bridge.tar.gz                  # Git-Bridge / MCP 服务镜像（约 387MB，必选，Git 操作与三方同步依赖）
   ├─ mongo-8.0.tar.gz                   # MongoDB 8.0（约 300MB）
   ├─ redis-7.tar.gz                     # Redis 7（约 42MB）
   ├─ images-manifest.json               # 镜像清单（变体、标签、SHA256、构建时间）
   └─ *.sha256                           # 各镜像包的 SHA256 校验文件
```

**多变体主镜像**：Overleaf 主镜像按 TeX Live 年度版本区分（2026 / 2025 / 2024 / 2023 / 2022），另附「高中版」精简镜像，部署时按所选变体加载对应镜像包（未选中的变体包自动跳过；磁盘紧张时可删除不用的变体包）：

| 变体 | 镜像包 | 体积 | 适用 |
|---|---|---|---|
| 完整版（TeX Live 2026，默认） | `sharelatex-server-pro-tex2026.tar.gz` | 约 3.5GB | 精选完整宏包集开箱即用，覆盖中文支持与常见期刊 / 模板宏包 |
| 完整版（TeX Live 2025） | `sharelatex-server-pro-tex2025.tar.gz` | 约 3.3GB | 与完整版等价，TeX Live 固定为 2025；文档依赖旧版宏包行为时选用 |
| 完整版（TeX Live 2024） | `sharelatex-server-pro-tex2024.tar.gz` | 约 3.2GB | 与完整版等价，TeX Live 固定为 2024；文档依赖旧版宏包行为时选用 |
| 完整版（TeX Live 2023） | `sharelatex-server-pro-tex2023.tar.gz` | 约 3.2GB | 与完整版等价，TeX Live 固定为 2023；同上 |
| 完整版（TeX Live 2022） | `sharelatex-server-pro-tex2022.tar.gz` | 约 3.0GB | 与完整版等价，TeX Live 固定为 2022；同上 |
| 高中版（精简） | `sharelatex-server-pro-hs.tar.gz` | 约 1.7GB | 面向高中九科（语数英 / 物化生 / 政史地）与技术选考（信息技术 / 通用技术）排版裁剪；缺宏包时经服务页「宏包管理」在线补装 |

上述全部包合计约 12.4GB，**不入 git 仓库**（`.gitignore` 已排除），Release 与网盘也都不再提供包含全部变体的单一整包。**网盘分发范围**：5 个年度主镜像在「按年份分的镜像」按年份提供，3 个基础包与清单在「通用镜像」提供；**「高中版（精简）」`hs` 包网盘暂未提供**，需自行构建或改选年度变体（详见「快速开始 → 主下载源（网盘）」）。需要自行重建镜像时，仓库提供四种 TeX Live 层 Dockerfile：`tools/runtime/texlive-packages/Dockerfile`（精选集合，完整版默认）、`tools/runtime/texlive-full/Dockerfile`（scheme-full 全量）、`tools/runtime/texlive-hs/Dockerfile`（高中版精简）、`tools/runtime/texlive-year/Dockerfile`（TeX Live 年度变体，`--build-arg TEXLIVE_YEAR` 指定年份），经 `tools/runtime/build-images.ps1` / `build-images.py` 一键构建（串联 Pandoc 层 → TeX Live 层 → `wslc save` → SHA256 清单）。获取方式任选其一：

| 方式 | 适用镜像 | 说明 |
|---|---|---|
| 网盘主下载源（按年份拆分） | 通用基础包 + 5 个年度主镜像 | 从「快速开始」下的「主下载源（网盘）」下载「通用镜像」全部文件与所需年份目录内的 `.tar.gz` / `.sha256`，全部平铺进 exe 同级的 `runtime\images\` |
| `wslc` 自助导出 | mongo / redis | 标准镜像：`wslc pull mongo:8.0` 后 `wslc save -o runtime\images\mongo-8.0.tar.gz mongo:8.0`（redis 同理） |
| 本仓库构建脚本 | sharelatex 多变体 / git-bridge / 高中版定制镜像 | `pwsh tools\runtime\build-images.ps1`（默认精选集合；`-Variant hs` 精简高中；`-Variant 2025` / `-Variant 2024` / `-Variant 2023` / `-Variant 2022` 年度变体；`-Variant full` scheme-full） |

**放置位置**：从网盘下载后按要求**平铺好**的 `runtime\`（或本地打包整合包里的 `runtime\`），放在 exe 同级；源码开发放在**仓库根** `runtime\images\`（构建后自动 junction 挂到输出目录，见下节）。启动器部署只扫描 `runtime\images\` 顶层的 `*.tar*` 文件。

</details>

<a id="development"></a>

<details>
<summary><strong>本地开发</strong></summary>

### 前置要求

| 依赖 | 版本 | 安装方式 |
|---|---|---|
| .NET SDK | 10 | [get.dot.net/10](https://get.dot.net/10) |
| WSL | 3.0+ | 管理员 PowerShell：`wsl --install --no-distribution`，再 `wsl --update` |
| 容器运行时 | WSLC | 随 WSL 3.0+ 内置，**无需 Docker Desktop** |

### 搭建步骤

```powershell
# 1. 克隆
git clone https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL.git
cd Ayaka-Leaf-PCL

# 2. 摆放 runtime：把上节获取的 4 个基础镜像包放到仓库根
#    runtime\images\sharelatex-server-pro-tex2026.tar.gz
#    runtime\images\git-bridge.tar.gz
#    runtime\images\mongo-8.0.tar.gz
#    runtime\images\redis-7.tar.gz
#    （可选变体包：sharelatex-server-pro-hs.tar.gz / sharelatex-server-pro-tex2025.tar.gz / sharelatex-server-pro-tex2024.tar.gz / sharelatex-server-pro-tex2023.tar.gz / sharelatex-server-pro-tex2022.tar.gz）

# 3. 构建并运行
dotnet run --project "Plain Craft Launcher 2"
```

> 💡 **从网盘准备开发用 `runtime`**：上面代码块要求的 4 个镜像包直接从网盘下载即可，不用打整包——3 个基础包（`git-bridge` / `mongo-8.0` / `redis-7`，连 `.sha256` 一起）在 `runtimes/通用镜像/`，`sharelatex-server-pro-tex2026.tar.gz`（连 `.sha256`）在 `runtimes/按年份分的镜像/TeXLive2026/`，以及 `images-manifest.json` 都在下载后放入**仓库根 `runtime\images\`** 平铺即可。可选其它年份包同样从对应 `TeXLive<年份>` 目录下载平铺（高中版 `hs` 包网盘未提供，需自行构建）。

也可以用 Visual Studio / Rider / VS Code 打开解决方案（`Plain Craft Launcher 2.slnx`）直接 F5。

**runtime junction 机制**：仓库根 `runtime\` 是镜像包的真实存放处；每次构建后，csproj 中的 `LinkAyakaleafRuntime` Target 会把输出目录 `bin\<配置>\net10.0-windows\runtime` 以目录联接（junction）指向它，`dotnet publish` 输出目录由 `LinkAyakaleafRuntimeOnPublish` 同样处理——避免每次构建复制约 12.4GB，应用运行时从 exe 旁的 `runtime\images` 读取。对仓库根 `runtime\` 的改动在下次运行时即时生效。注意：在「镜像」页回收共用目录的离线包，会影响所有指向同一 `runtime\` 的副本。

**首次运行流程**：注册本地用户并登录 → 「服务」页右侧「部署内嵌运行时」卡片点击「**开始部署**」（自动加载镜像、初始化 MongoDB 副本集）→ 左侧点击「**启动 Ayakaleaf**」→ 就绪后点击「**打开工作台**」或「**在浏览器中打开**」。可用 `wslc images` 确认镜像、`wslc list` 确认容器（mongo / redis / overleaf；启用 Git-Bridge 时另见 git-bridge 容器）均已就绪。

</details>

<details>
<summary><strong>发布与分发（Release）</strong></summary>

主程序统一从 [GitHub Releases](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases) 下载，运行时镜像从「快速开始」下的「主下载源（网盘）」按「通用镜像 + 年份主镜像」分别获取；**Release 仅附带主程序与轻量协作客户端，不再附带运行时包**。附件如下（轻量端独立编号，版本号与主程序不同）：

| 附件 | 说明 |
|---|---|
| `AyakaLauncher_Release_x64.exe`（+ `.sha256`） | x64 主程序，Framework-dependent 单文件，需 [.NET 10 Desktop Runtime](https://get.dot.net/10) |
| `AyakaLauncher_Release_arm64.exe`（+ `.sha256`） | ARM64 主程序（文件名中为小写 `arm64`），需求同上 |
| `AyakaCollabLite_<版本>_x64.zip` / `AyakaCollabLite_<版本>_arm64.zip`（+ `.sha256`） | 标准版轻量协作客户端（≤ 50MB），完整解压后运行 `CollabLite.bat` |
| `AyakaCollabLite-Rust_<版本>_x64.zip` / `AyakaCollabLite-Rust_<版本>_arm64.zip`（+ `.sha256`） | Rust 版轻量协作客户端（≤ 50MB），完整解压后运行 `collab-lite.exe` |

> ℹ️ **发布渠道差异**：推送 `v*` 标签触发的 CI（`.github/workflows/release.yml`）自动上传主程序（x64 / arm64）与 **Rust 版**轻量端（x64 / arm64）；**标准版**轻量端由 `python release.py --upload ... --with-collab-lite` 一并上传，或由维护者手动补充到同一 Release。下载时以 Release 页实际列出的文件为准。

> 轻量端自 v2.2.9 起独立编号。需要本次协作改进时，请下载 v2.2.12 发布页中的安装包。

> 📌 **运行时说明**：网盘运行时在 `runtimes/` 下分为「通用镜像」（`git-bridge` / `mongo-8.0` / `redis-7` 与清单）和「按年份分的镜像」（`TeXLive2022`–`TeXLive2026` 五个年份子目录），均为 `.tar.gz` 散装包附 `.sha256`，按需下载后平铺进 `runtime\images\`。年度主镜像均内置 Pandoc 3.x 与中文支持；**网盘暂未提供高中版精简包**（高中版镜像需自行构建，其缺宏包可经服务页「宏包管理」面板在线补装）。

### 部署步骤

1. 从 [GitHub Releases](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases) 下载 `AyakaLauncher_Release_<平台>.exe`（`<平台>` 为 `x64` 或 `arm64`），放到一个干净目录
2. 按「快速开始 → 主下载源（网盘）」下载 `通用镜像` 全部 7 个文件与所选年份目录的 `.tar.gz` + `.sha256`，在 exe 同级建 `runtime\images\` 并**全部平铺**放入（至少包含 `git-bridge.tar.gz`、`mongo-8.0.tar.gz`、`redis-7.tar.gz` 与所选年份 `sharelatex-server-pro-tex20XX.tar.gz` 四个镜像包）
3. 若下载的不是 2026 年份，先在启动器「镜像」页把变体切到对应年份；运行 exe，按「快速开始」完成首次部署

### 运行时包的分发方式

运行时镜像不入库，干净的 CI 构建机无法凭空生成运行时包。因此 **Release 不附带运行时，对外统一由网盘「通用镜像 + 按年份拆分的主镜像」散装分发**（不再使用网盘整包 `runtime.7z`）。本机执行 `pwsh release.ps1` / `python release.py` 仍会在 `release\` 下生成 `runtime.zip`（加 `-WithBundle` 时生成整合包），供本机整合与离线分发使用，但不会上传到 Release。

### 为什么 runtime 不进入代码仓库

单个主镜像包约 3.0–3.6GB（sharelatex-server-pro 完整版），远超 GitHub 普通仓库 100MB 的单文件限制，因此运行时镜像不打入 git，也不随 Release 附件分发，改由网盘按通用基础包与 TeX Live 年份拆分提供。仓库内的 `runtime\` 目录仅供本机开发使用，已在 `.gitignore` 中忽略。

### 本地打包

打包脚本有 PowerShell 与 Python 两个等价实现（`release.ps1` / `release.py`），任选其一：

```powershell
# PowerShell 版：x64 与 arm64 分别构建（-Platform 省略时默认 auto 自动探测本机架构）
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform x64
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform arm64
```

```bash
# Python 版（需要 Python 3.9+，仅标准库）：x64 与 arm64
python release.py --configuration Release --platform x64
python release.py --configuration Release --platform arm64
```

```powershell
# 可选：同时产出整合包（Python 版把 -WithBundle 换成 --with-bundle）
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform x64 -WithBundle
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform arm64 -WithBundle

# 可选：用 -Images 精选 Overleaf 变体（Python 版用 --images），减小包体
# 合法值：2026 / hs / 2025 / 2024 / 2023 / 2022 逗号组合，或 all（默认）
# 注意：4 个基础镜像（含 2026 完整版）无论白名单如何都必须预先齐备
pwsh -ExecutionPolicy Bypass -File release.ps1 -Platform x64 -Images 2026,hs

# 可选：随发布一并构建轻量协作客户端（两个版本各有独立开关）
# Python 版分别对应 --with-collab-lite 与 --with-rust-collab-lite（首次构建需联网下载 EasyTier 并校验哈希）
pwsh -ExecutionPolicy Bypass -File release.ps1 -Platform x64 -WithCollabLite -WithRustCollabLite
```

> `runtime.zip` 与平台无关，arm64 重跑仅重新打包覆盖、内容不变；Release 与网盘均不再分发这份 `runtime.zip`（网盘直接分发拆分的 `.tar.gz` 镜像包），它仅供本机整合包与离线分发使用。

打包前脚本依次执行以下校验：
1. 项目根必须存在 `runtime\` 目录：不存在则脚本报错退出，提示先准备运行时镜像再放入
2. `runtime\images\` 下四个必备镜像——`sharelatex-server-pro-tex2026.tar.gz`、`git-bridge.tar.gz`、`mongo-8.0.tar.gz`、`redis-7.tar.gz`——必须全部存在（即使使用 `-Images` 精选其他变体，这四个也不会豁免）。按当前网盘结构，前 3 个基础包来自「通用镜像」，2026 主镜像来自「按年份分的镜像/TeXLive2026」，本地打包前**至少**要把这两个目录的文件下载并平铺到项目根 `runtime\images\`；`-Images` 另选的年份变体也须先把对应 `TeXLive<年份>` 目录的包下载平铺（高中版 `hs` 包网盘未提供，选 `hs` 前须先用构建脚本自行生成 `sharelatex-server-pro-hs.tar.gz`）

| 产物 | 触发条件 | 说明 |
|---|---|---|
| `release\AyakaLauncher_<配置>_<平台>.exe` | 默认 | 本地构建的主程序（`<平台>` 为 `x64` / `arm64`）；`--upload` 或 CI 上传时会以 `AyakaLauncher_Release_<平台>.exe` 命名 |
| `release\runtime.zip` | 默认 | 内嵌运行时镜像包（受 `-Images` 白名单影响），全量约 12.4GB，仅供本机整合包使用，不再随 Release 分发 |
| `release\AyakaLauncher_<版本>_<配置>_<平台>.zip` | 加 `-WithBundle` / `--with-bundle` | exe + runtime 整合包（受 `-Images` 白名单影响），全量约 12.4GB，适合离线分发 |
| `release\AyakaCollabLite_<版本>_<平台>.zip`（+ `.sha256`） | 默认校验已有产物 / `-WithCollabLite`（`--with-collab-lite`）时先构建 | 标准版轻量协作客户端安装包（≤ 50MB） |
| `release\AyakaCollabLite-Rust_<版本>_<平台>.zip`（+ `.sha256`） | 默认校验已有产物 / `-WithRustCollabLite`（`--with-rust-collab-lite`）时先构建 | Rust 版轻量协作客户端安装包（≤ 50MB） |
| `dist\AyakaLauncher.exe` | `dist\` 存在时自动同步 | 本机日常运行目录（runtime 以 junction 挂载）随发布刷新；启动器正在运行时仅告警跳过 |

**上传 GitHub Release（Python 版）**：`release.py` 额外支持 `--upload` 模式（需已登录的 [GitHub CLI `gh`](https://cli.github.com/)，未检测到 `gh` 时改为打印完整手动上传清单），按 `--platform`（支持逗号分隔如 `x64,arm64`）逐平台构建主程序并附带 SHA256 文件及已有 / 指定构建的轻量端包（`--upload` 不上传 `runtime.zip` 或整合包）：

```powershell
python release.py --upload --platform x64,arm64 --tag v2.2.12 --notes-file .github/release-notes/v2.2.12.md --with-collab-lite --with-rust-collab-lite
```

打包仅用各语言标准库（PowerShell 的 `System.IO.Compression` / Python 的 `zipfile`），无第三方依赖。本机日常运行无需打包——`dist\` 与构建输出目录的 runtime 均已通过 junction 挂好。

</details>

## 许可与致谢

- `Plain Craft Launcher 2/` 使用 [上游自定义许可证](Plain%20Craft%20Launcher%202/LICENCE)
- 其余目录使用 [Apache License 2.0](LICENSE)

<details>
<summary><strong>致谢</strong></summary>

- [PCL Community Edition](https://github.com/PCL-Community/PCL-CE) —— UI 框架与工程基础
- [Meloong-Git/PCL](https://github.com/Meloong-Git/PCL) —— 上游原项目
- [Overleaf](https://github.com/overleaf/overleaf) —— 内嵌的协作 LaTeX 服务
- [Ayakaleaf](https://github.com/ayaka-notes/ayakaleaf-pro) —— 上游 Overleaf 定制服务端，本项目内嵌运行时与工作台的服务端来源
- [Campfire](https://github.com/Xocio/Campfire) —— 异地 / 异网协作方案与「營火橘」主题色的设计参考
- [LaTeX-Workshop](https://github.com/James-Yu/LaTeX-Workshop) —— 符号面板拓展所采纳的全量符号集来源

</details>
