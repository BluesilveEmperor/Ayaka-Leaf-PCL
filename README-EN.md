<h1 align="center">
  <img src=".github/readme/banner.svg" width="100%" alt="AyakaLauncher · LaTeX for Windows">
</h1>

<p align="center">
  <a href="README.md">简体中文</a> &nbsp;·&nbsp; <strong>English</strong> &nbsp;·&nbsp; <a href="README-ZH_TW.md">繁體中文</a>
</p>

<p align="center">
  Run your own Overleaf server on Windows. Write LaTeX, preview PDFs and edit with teammates in real time.
</p>

<p align="center">
  <a href="#quick-start">Setup</a> &nbsp;·&nbsp; <a href="#remote-collab">Collaboration</a> &nbsp;·&nbsp; <a href="#project-export">PDF &amp; ZIP</a> &nbsp;·&nbsp; <a href="#guides">Guides</a>
</p>

## Downloads &nbsp; [v2.2.12](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/tag/v2.2.12)

| Windows client | x64 | ARM64 |
| --- | :---: | :---: |
| **AyakaLauncher** · Write locally or host a project | [EXE](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaLauncher_Release_x64.exe) | [EXE](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaLauncher_Release_arm64.exe) |
| **AyakaCollabLite** · [Join remotely](#collab-lite) (Rust) | [ZIP](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaCollabLite-Rust_1.4.0_x64.zip) | [ZIP](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaCollabLite-Rust_1.4.0_arm64.zip) |

**First install** also requires [runtime images](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd) (code `Lkmd`, ~4.5 GB).<br>
**On the same LAN**, open the host’s URL in a browser.

> **v2.2.12** · Review conflicts, merge individual edits and preview drafts as PDFs. Project members can view sync activity in the editor. Hosts should restart the service after updating. Upgrade older lightweight clients to 1.4.0 manually. [Release notes](.github/release-notes/v2.2.12.md)

<a id="quick-start"></a>

## Set up a local workspace

Use Windows 10 21H2 or later, or Windows 11. If someone else hosts the project, skip to [joining a session](#remote-collab).

1. **Prepare Windows.** Install the [.NET 10 Desktop Runtime](https://get.dot.net/10) for your architecture. In an elevated PowerShell, run these commands to install and update WSL to 3.0 or later.

   ```powershell
   wsl --install --no-distribution
   wsl --update
   ```

2. **Get the images.** Under `runtimes/` on Baidu Netdisk, download all seven files in `通用镜像` and both files from one year under `按年份分的镜像`. The default is `TeXLive2026`.

3. **Place the files.** Create `runtime\images\` next to the launcher EXE. Put all nine files directly inside it. Keep the `.tar.gz` archives intact and omit the year subfolder.

4. **Open the workbench.** Run the launcher, register locally and sign in. If you picked a different year, select it on the 镜像 tab first. On the 服务 tab, click 开始部署 (deploy), 启动 Ayakaleaf (start), then 打开工作台 (open workbench).

<details>
<summary><strong>Image layout, checksums and alternate downloads</strong></summary>

### Primary download sources (cloud drives)

Runtime images are distributed via **Baidu Netdisk**. **The cloud drive now splits `server-pro` main images by TeX Live year** as individual `.tar.gz` archives (each with a matching `.sha256`), alongside a separate common base-image folder — **no longer organized into launcher-version folders, and no monolithic `runtime.7z`** (if files on the share page lag behind, go by what is actually listed there):

Share link: [Ayaka-Leaf-PCL (Baidu Netdisk, extraction code `Lkmd`)](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd)

**Folder layout on the share** (inside `runtimes/` under the share's root `Ayaka-Leaf-PCL/` folder):

```
runtimes/
├─ 通用镜像/                                # Common base images — download once for all years (~730MB total)
│  ├─ git-bridge.tar.gz + .sha256          # ~387MB, Git-Bridge / sync base image
│  ├─ mongo-8.0.tar.gz + .sha256           # ~300MB, MongoDB 8.0
│  ├─ redis-7.tar.gz + .sha256             # ~42MB, Redis 7
│  └─ images-manifest.json                 # Image manifest (offline archive checks & packaging checks)
└─ 按年份分的镜像/                            # Yearly main images — pick a year, one folder per year
   ├─ TeXLive2026/  → sharelatex-server-pro-tex2026.tar.gz + .sha256 (~3.5GB, default, recommended)
   ├─ TeXLive2025/  → sharelatex-server-pro-tex2025.tar.gz + .sha256 (~3.3GB)
   ├─ TeXLive2024/  → sharelatex-server-pro-tex2024.tar.gz + .sha256 (~3.2GB)
   ├─ TeXLive2023/  → sharelatex-server-pro-tex2023.tar.gz + .sha256 (~3.2GB)
   └─ TeXLive2022/  → sharelatex-server-pro-tex2022.tar.gz + .sha256 (~3.0GB)
```

(The share root also contains a `Launcher/` folder for fallback executables and a legacy note folder — ignore them unless needed.)

**How to download & lay out files (important: flatten into `runtime\images\`)**:

1. **Download the common images**: open `runtimes/通用镜像/` and download **all 7 files** (3 base `.tar.gz` archives, their 3 `.sha256` files and `images-manifest.json`).
2. **Download your chosen year(s)**: open `runtimes/按年份分的镜像/TeXLive<year>/` and download that folder's `.tar.gz` and its matching `.sha256`. Choosing **`TeXLive2026`** is the simplest (it matches the launcher's default variant); pick 2025 / 2024 / 2023 / 2022 if a document relies on older package behavior, or download several years if you want them all locally.
3. **Merge them flat**: next to the exe, create `runtime\images\` and place **every downloaded file directly into that folder** — do not leave them inside `通用镜像` or `TeXLive20XX` subfolders. With only 2026 downloaded, the result looks like this:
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
4. **Match the selected variant**: deployment only loads the main image tarball for the currently selected variant and skips unselected yearly variants, so downloading multiple years costs no extra load time. Before deploying, make sure the variant chosen on the `镜像` (Images) tab matches a `sharelatex-server-pro-tex20XX.tar.gz` present in `runtime\images\` (the default 2026 already matches `TeXLive2026`).

**Notes**:

- **The High-school trimmed image (`hs`) is not currently on the cloud drives**: `sharelatex-server-pro-hs.tar.gz` is not included in the share. If you select "高中版（精简）" without that file, clicking deploy fails with a clear message that the variant archive is missing — switch back to a downloaded yearly variant. If you need the High-school image, build it yourself with `pwsh tools\runtime\build-images.ps1 -Variant hs` and put the tarball into `runtime\images\`.
- **Keep each `.sha256` next to its `.tar.gz`**: before loading an image the launcher verifies its sidecar `.sha256` (named by replacing `.tar.gz` with `.sha256`) and refuses to load a mismatched archive.
- **Runtime images are no longer tied to launcher-version folders**: after updating the launcher you normally reuse your existing `runtime\images\` — only fetch a newer archive and restart the service if you want an updated image (data volumes are preserved).

### Alternative download: launcher executable (cloud drives)

GitHub Releases is the **primary channel** for the executable. If GitHub is inconvenient, `AyakaLauncher_Release_x64.exe` / `AyakaLauncher_Release_arm64.exe` can also be fetched from the **same Baidu Netdisk share** used for runtime images (extraction code `Lkmd`):

[Ayaka-Leaf-PCL — Baidu Netdisk share](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd)
> 📁 **Where on the share**: fallback executables live in the `Launcher/` folder at the share root (`Ayaka-Leaf-PCL/Launcher/`) — **no longer inside per-version folders**. **Check the actual files in that folder**: if `Launcher/` is empty or has not been updated with the current version yet, download the executable from GitHub Releases above and get the image tarballs from `runtimes/` on the cloud share. The executable and cloud-drive image archives are no longer tied together by version-named folders.

</details>

<details>
<summary><strong>System requirements and first launch</strong></summary>

| Operating system | Support | Requirements |
|---|---|---|
| Windows 10 21H2+ / Windows 11 (x64 / ARM64) | ✅ Fully supported | [.NET 10 Desktop Runtime](https://get.dot.net/10) (matching the executable's architecture) + WSL 3.0+ |
| Windows 10 1809 - 21H2 | ⚠️ Requires manually upgrading WSL to 3.0+ | Same as above |
| Windows 7 / 8 / 8.1 | ❌ Not supported | / |
| macOS / Linux | ❌ Not supported | WPF, WebView2 and WSLC containers are Windows-only |

On the "服务" (Service) page, in order:
- On first use, click **开始部署** (Deploy) on the "部署内嵌运行时" card on the right (loads images and initializes the MongoDB replica set automatically; if the environment is not ready it jumps to the environment self-check page — repair there and come back to deploy. If you downloaded a yearly image other than 2026, switch the runtime image variant on the `镜像` tab to the matching year before deploying)
- Click **启动 Ayakaleaf** (Start Ayakaleaf) on the left (live progress is shown and readiness is probed automatically)
- Once the status reads **运行中** (Running), click **打开工作台** (embedded WebView2) or **在浏览器中打开** (system default browser auto sign-in, 30-day persistent session) — both verify the session first, silently sign in again once if expired, and land directly on the project list (default port `8080`, https when local TLS is active, port configurable)

> ⚠️ `runtime\` holds the container image runtime and must stay **next to the exe — do not split it up or rename it**. The exe itself contains no images; deployment fails without `runtime\images\`.

</details>

<a id="remote-collab"></a>

## Join a session

<a id="collab-lite"></a>

1. **Host.** Start the service. Under 协作 → 我是房主, click 开启协作 and send the invite code privately.
2. **Teammate.** Extract the entire Rust client ZIP, keeping the `easytier\` folder next to `collab-lite.exe`. Run the EXE, paste the code, join the session and open the collaboration page.

**Client updates**　Starting with 1.4.0, both Rust and PowerShell clients check the launcher's stable GitHub Releases channel at startup. Disconnect and click 更新至 … in the title bar to verify, install and restart. The device ID and paired accounts are preserved. Earlier clients require a one-time manual ZIP upgrade.

**Shared TeX packages**　After the host updates the launcher, restarts the service and opens collaboration, online teammates using either client or the full launcher can use 宏包管理 in the editor toolbar on projects the host has shared directly with them as editors. Changes affect all projects on the host. The host can review accounts, projects, times, actions and results under 协作 → 我是房主 → 查看宏包操作记录 or in `data/ayakaleaf/collab-packages.log`.

<a id="share-project"></a>

**Only seeing “Welcome to Ayakaleaf” after signing in?** The code connects you to the host’s server. Access to an existing project requires a separate invitation.

1. **Host** — Open **协作 → 网络成员** (Collaboration → Network members). Check the teammate’s IP address and account email, then click **复制邮箱** (Copy email) on their row.
2. **Host** — Open the project, click **Share**, paste the email, choose view or edit access and send the invitation.
3. **Teammate** — Refresh the project list, accept the invitation and open the shared project.

<details>
<summary><strong>Missing email or pairing problems</strong></summary>

If the copy button is missing, check that both clients support email sharing. For older clients or long names without a unique match, the teammate can copy the address from the lightweight client’s account panel and send it to the host. Other members of the collaboration network can also see the email identifier.

[Launcher v2.2.12](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/tag/v2.2.12) includes the Rust client `1.4.0` for x64 and ARM64. The client has its own version number. Choose the ZIP from the same release as the host.

**Choosing an edition**

| Edition | Launch | Requirements | UI & highlights | Package name (+ `.sha256`) |
|---|---|---|---|---|
| Standard (PowerShell) | Extract fully and double-click `CollabLite.bat` (keep the `easytier\` subfolder next to the bat) | Windows built-in PowerShell 5.1 + WinForms, zero extra runtime | Rounded cards and buttons, rounded language dropdown menu; password re-hides automatically when switching windows or after copying | `AyakaCollabLite_<version>_x64.zip` / `_arm64.zip` |
| Rust | Extract fully and double-click `collab-lite.exe` (keep the `easytier\` subfolder next to the exe) | Native executable (egui UI); no .NET or PowerShell needed | Compact and lightweight; fixed a bug where "retry pairing" did not re-enter the pairing flow | `AyakaCollabLite-Rust_<version>_x64.zip` / `_arm64.zip` |

Both editions ship x64 and arm64 packages. **Always extract the whole archive** before running — no full launcher installation needed.

**How to use**

1. Paste the host's invite code, optionally enter a display name (defaults to `guest`), and click **加入协作** (Join). The client joins the virtual network, finds the host, sets up port forwards and automatically creates and pairs a collab account.
2. Once connected, pick one of the interface languages enabled by the host from the dropdown and click **打开协作页面** (Open collaboration page). After pairing, the browser opens the project list already signed in (session validity is checked first). To sign in manually, copy the email and password separately (the password is hidden by default).
3. If pairing fails, check the connection log and click **重试配对** (Retry pairing). Changing the display name can cause the client to reconnect.
4. If the session expires, disconnect and rejoin, or copy the email and password to sign in manually in the browser.
5. If the project is missing after sign-in, follow [the project invitation steps](#share-project).

**Security details**

- Passwords are masked by default (the Standard edition re-masks them after window focus changes or copying).
- Connection logs no longer print the full invite code, making screenshots and log sharing safer.

**Interoperability with the full launcher**

Fully interoperable with the full launcher's collaboration feature: the host clicks **开启协作** in the full launcher, and peers join with either the full launcher's **加入协作** or either lightweight edition — networking parameters and collab-account rules are identical. Rejoining the same invite code from the same machine reuses the same account, and credentials are stored in a local `collab-accounts` folder encrypted with Windows DPAPI.

</details>

<details>
<summary><strong>Remote networking, privacy and relays</strong></summary>

Remote peers can join your Overleaf service with an invite code — no public IP or port mapping required. The virtual network is powered by [EasyTier](https://github.com/EasyTier/EasyTier) (Apache-2.0); on first use the collaboration component is downloaded automatically from the official release channels — nothing to install manually. The "协作" (Collab) tab shows side-by-side panels for **我是房主** (I'm the host) and **我是队友** (I'm a teammate), switching to progress / port-forwarding panels automatically once connected.

**Host**

1. Start the service on the "服务" page, then open the "协作" tab and click **开启协作** under "我是房主"
2. Click **复制邀请码** and send the generated code (format `A/XXXX-XXXX-XXXX-XXXX`) to your teammates
3. Wait for peers to join; the **网络成员** section shows live connection status, the member list refreshes automatically showing each member's connection type (direct / relayed) and latency
4. After a peer joins, a collab account is created automatically for them (tagged with a "Collab" badge in the Account Center — opened from the **账户** button on the left of the service page — and showing the peer's display name); it can be disabled, password-reset or deleted like any normal account

**Guest**

1. Open this launcher, go to the "协作" tab, paste the invite code under "我是队友" (pasting a whole block of text containing the code is fine — the active code inside is recognized automatically); optionally enter a display name (defaults to the local user name, used to generate the collab account) and click **加入协作**
2. Joining is fully automatic: connect to public nodes → find the host → establish one local port forward per interface language enabled by the host (the host's port number is reused locally; if occupied, a free port is picked automatically)
3. Once joined, the page switches to the forwarding panel listing the per-language access addresses (e.g. `简体中文：http://localhost:8081`); click **打开工作台** to enter the host's service (switchable between the interface languages the host has enabled), or open the listed addresses directly in a browser
4. Automatic collab-account pairing: after joining, the launcher creates the collab account and signs you in automatically (no registration needed — a login only counts as successful when the server returns a redirect to `/project` and issues a fresh session cookie, so anonymous sessions are never mistaken for logged-in ones). **打开工作台** enters already signed in, ready for real-time co-editing; joining the same invite code again reuses the same account instead of creating a duplicate. If pairing fails, the port forwards still work; the page shows the reason in Chinese with a one-click **重试配对** button

**Both sides**

- The collab session survives page switches; "停止协作" (Stop Collaboration) disconnects at any time, and the network component is cleaned up automatically when the launcher exits
- Once the host stops the collaboration, all peers lose access immediately
- If it sits on connecting to public nodes for a long time, the built-in nodes are usually unreachable due to a restricted network — configure custom relay nodes (see below)

**Privacy & security**

- Traffic is end-to-end encrypted; public relay nodes only forward ciphertext and cannot decrypt contents; P2P direct connection is preferred whenever possible, with relay as fallback only
- The host-side whitelist only exposes the Overleaf service ports — no other local port is reachable
- The invite code is the network key (16 characters, with a checksum digit against typos); do not share it publicly. If it leaks, the host can stop the collaboration and click **开启协作** again — a new code is generated and the old one becomes invalid
- Advanced options via the `AyakaleafCollab*` config entries: "hide IP" (neither side can see the other's virtual IP), "direct only" (disables the relay fallback)

**Network nodes**

Five community relay nodes are connected automatically by default; custom nodes (`tcp://` / `udp://` / `wss://` / `https://`, comma-separated) can be configured when the network is restricted and are appended after the built-in ones.

</details>

<details>
<summary><strong>Team Collaboration (LAN Sharing)</strong></summary>

Peers on the same LAN can reach your Overleaf service with just a browser — register accounts (subject to the registration policy) and co-edit documents in real time.

**Host (you)**

1. Start the service on the "服务" (Service) page
2. In the "网络与协作" (Networking & Collaboration) card on the right, check "允许局域网访问" (Allow LAN access); the card then shows the default access address (teammate access address, e.g. `http://192.168.1.100:8080`; when the Simplified Chinese interface is enabled, its port address is listed too)
3. Restart the service for the change to take effect (this toggle requires a service restart). Teammate registration permission is controlled under **Settings → Security** — if you want teammates to self-register, make sure the registration policy is "开放" (open)
4. Send the displayed access address to peers on the same LAN

**Peers**

1. Open the address shared by the host in a browser, on any device on the same LAN (PC / tablet / phone all work)
2. On first visit, register an account (or sign in to an existing one)
3. Then create / join projects and co-edit with the host and other peers in real time

**Notes**

- The address uses the host machine's LAN IP and refreshes automatically on network changes (Wi-Fi ↔ hotspot, etc.); VPN / TUN virtual adapters (Mihomo / Clash, etc.) are excluded automatically, so a proxy adapter IP never shows up by mistake
- After turning the toggle off and restarting the service, the service goes back to localhost-only access
- Peers share the host's service and project space; the practical peer limit is the host machine's performance

</details>

<a id="project-export"></a>

## Download a PDF or export a project ZIP

**Compiled PDF** — Compile the project, then click the download button in the preview pane or choose **File → Download → Download as PDF**.

**Project source** — Use the download button in the project list or choose **File → Download → Download as source (.zip)** in the editor. The workbench and external browsers export a single project as `project-name-portable.zip` by default. Bulk downloads, version history, local sync and MCP operations keep the original files.

<details>
<summary><strong>Portable ZIPs, original files and local builds</strong></summary>

- **Reference cleanup**:
  - Completes `.tex` or image extensions for static `\input` / `\includegraphics` references that resolve to a unique file (including relative subdirectory paths). Comments, `verbatim` / `lstlisting` environments, macro-generated dynamic paths and custom `\graphicspath` settings are left untouched, and ambiguous same-name matches are never guessed.
  - Images with non-ASCII (e.g. CJK) names or paths longer than 100 characters get short-name copies like `ayaka-img-1.png` alongside updated references; **original image files are kept in the archive**, so macros or scripts still referencing the original path continue to work.
- **`AYAKA-BUILD.txt` included**: records main-file candidates (files containing `\documentclass`), the number of adjusted references, the short-name alias mapping, and a list of paths that could not be statically confirmed and were left unchanged for you to check against compile logs (never overwrites an existing file of that name).
- **Original ZIP anytime**: a toast card appears at the bottom-right after export with a **下载原始 ZIP** (download original ZIP) link, available for 16 seconds. If the archive is too large or cannot be converted statically (e.g. ZIP over 256MB, excessive TeX source size or non-UTF-8 `.tex` encoding), it automatically falls back to saving the original ZIP with an explanation. The project on the server is never modified.
- **Extract and compile properly**: **extract everything into a short path, keeping the subfolder structure**, and do not double-click `.tex` inside the zip. Set your editor's working directory to the extracted root and compile from there with the same TeX engine and packages as the project.
- **After upgrading the launcher**: refresh already-open project pages, or re-enter via **在浏览器中打开** / **打开工作台** in the updated launcher to load the new export script.

</details>

<a id="guides"></a>

## User guides

Start from a template or import Word or Markdown. After compiling, select a formula to find it in the PDF, or click the PDF to jump back to the source.

[Folder sync](#folder-sync) · [AI integration](#agent-mcp) · [Build and package](#development)

<details>
<summary><strong>Template Gallery</strong></summary>

Templates can be browsed in three ways, all backed by the same catalog:

- **Standalone gallery window**: click the **LaTeX 模板画廊** item on the right side of the service page, or click the **本地画廊** button in the top navbar of the project list (in the embedded workbench it opens the standalone window; in an external browser it opens the web gallery in a new tab). The catalog has 100 entries in five categories — university theses (高校论文), general theses (通用学位论文), teaching & exams (教学考试), competitions (竞赛报告) and journals (期刊投稿) — filterable by category, degree level (bachelor / master / PhD / general), subject / publisher / layout and acquisition mode (local / on demand / upstream download / source link). **63 projects include source ZIPs and 3 download on demand.** All 66 previews work offline. Creating or exporting a collected project fetches its pinned files from GitHub, verifies SHA-256 hashes and caches the files locally. Select **下载 ZIP** to save a copy. With the service running, select **用此模板新建** to create a project in the workbench with pdfLaTeX or XeLaTeX configured automatically. Non-local entries link to upstream downloads or sources. The window also links to the server-side template page (**工作台画廊**). If WebView2 fails to initialize, it offers **保存独立画廊（HTML）** — a single offline HTML file you can open in a browser to search, preview and download ZIPs.
- **Share a template you maintain.** The gallery includes undergraduate thesis templates for Lishui University and Xinjiang Normal University, plus both master's tracks at Xinjiang Normal University, from [LaTeX-Templates-Collected](https://github.com/BluesilveEmperor/LaTeX-Templates-Collected). To suggest your own, [open an issue](https://github.com/BluesilveEmperor/LaTeX-Templates-Collected/issues/new) with a project link, intended use, build instructions and license, or submit a pull request. University listings identify locally written examples and link to the upstream document class. Templates from the collection show their source and revision.
- **Hosted web gallery (`/ayaka-gallery/`)**: the service hosts the gallery site automatically and injects the navbar entry, so you can browse, preview and download local template ZIPs in a browser without opening the launcher. When signed in to the site you can also create projects directly with automatic compiler selection. Gallery files and scripts are checked and replenished on service start and whenever you open the browser or workbench from the launcher — so after updating the launcher they refresh on the next open even if the container was never restarted.
- **Automatic built-in template import**: enabled from the very first service start — there is no manual toggle, force-update or retry-failed button anymore. Once the service is ready, five built-in templates are imported in the background and existing titles are skipped. Signed-in users find them on the Overleaf Templates page (`/templates`) or in the new-project template picker.

</details>

<details>
<summary><strong>Editor Sync</strong></summary>

Select a piece of formula code in the workbench and the PDF pane jumps to the rendered formula and highlights it — no need to click Sync to PDF in the toolbar:

- Supports `$…$`, `$$…$$`, `\(…\)`, `\[…\]` and `\begin{}` environments such as `equation`, `align`, `gather`, `multline`, `split`, `cases`, `matrix`
- Only formula selections trigger it; selecting plain text, copying and pasting are unaffected
- Requires a successfully compiled PDF; it stays silent when no PDF exists (no error toasts)
- Highlight boxes come from SyncTeX positions, refined by local geometry disambiguation and ink scanning, so they wrap the actual content even in multi-line environments and multi-column layouts

</details>

<a id="folder-sync"></a>

<details>
<summary><strong>Local Folder Sync (Two-way)</strong></summary>

Bind an Ayakaleaf project to a local folder with two-way sync and get a hybrid "edit locally, compile on Overleaf" workflow:

1. Open **本地同步管理** on the launcher’s service page and choose a project.
2. Select a local folder, preferably an empty one, and confirm the binding.
3. Once bound, the first sync round pulls the project content down automatically; from then on, both directions sync automatically:
   - **Local → workbench**: when a local editor (VS Code / TeXstudio / Notepad, etc.) saves a file, it is pushed to the server automatically and connected collaborators see the update in real time
   - **Workbench → local**: changes made in the workbench (including edits by collaborators) are pulled back to the local folder automatically
   - Local watching is near-real-time (~1.5s debounce), the remote polling cycle is 30 seconds; syncing is skipped automatically while the service is down and resumes when it is back

**Conflict rules (never a silent overwrite)**: when the same file is changed on both ends with different content, the remote version is written to disk as the current one and the local modification is saved as a conflict copy `name.conflict-YYYYMMDD-HHMMSS.ext`, with an explicit prompt — both versions are kept and you decide which one to keep.

- Open **冲突与活动** beside the binding for the latest 500 local events and pending conflicts. Compare the common snapshot, local copy and shared document. Choose individual edits, save a draft or preview a temporary PDF. If a teammate saves again, compare again before submitting. The original backup stays on disk.
- **同步活动** in the editor shows published project changes and history authors. Readers can compare text and keep drafts in the current browser tab. The server checks editing rights and document version at submission.
- The host must restart the service with the updated launcher and refresh the editor. Local drafts, snapshots and events remain in %LOCALAPPDATA%\Ayakaleaf\Sync after unbinding. PDF previews use a temporary build separate from the shared project.

**Binding management**: for each binding, the management window offers "Sync now", "Pause / resume", "Open folder" and "Unbind"; unbinding only stops automatic syncing — local files and the manifest are kept. Binding configuration persists with the launcher and watching resumes automatically after a restart.

**v1 scope limits** (to evolve in later versions):

- Deletes / renames are not propagated automatically: files deleted locally stay on the remote, and files deleted remotely stay local
- Modifying an existing binary file (e.g. an image) cannot be pushed (replace it in the workbench instead); newly added binary files upload fine
- Compile artifacts and temporary files (`.aux` / `.log` / `.synctex.gz`, etc.) are excluded automatically and never synced to the workbench

</details>

<a id="agent-mcp"></a>

<details>
<summary><strong>AI Agent Access (MCP)</strong></summary>

Expose the local Ayakaleaf instance to local AI coding assistants. With the launcher's **single local MCP connection** (the config contains only one MCP server named `ayakaleaf` and no Overleaf personal access token), an agent can deploy, start/stop and inspect the service and logs, and inside projects list, read, patch or rewrite source files, upload binary assets and trigger compiles:

1. Open **Settings → AI agents (MCP)** (under **Ayakaleaf features**). On the **Local MCP server** card check **Enable** (default port `8090`, loopback-only `127.0.0.1`, endpoint `http://127.0.0.1:8090/mcp`, Bearer-token auth; click **Copy URL** to copy the endpoint URL)
2. Start the service and click **Refresh**, then pick a **Default project** in the dropdown (project tools may omit `project_id` and act on it; choose **Specify a project each time** to require an explicit `project_id` on every call)
3. In **Client configuration** pick your client in the **Client** dropdown (`ChatGPT Codex` / `Claude Code` / `DevEco Code` / `ZCode` / `WorkBuddy` / `Antigravity` / generic JSON) and click **Copy config**. Paste or merge it as shown below — **the page automatically re-masks the token after copying**
4. Restart your client (for Claude Code, run the copied command in a terminal). Once connected, have the agent call `overleaf_context` once to get service status, the default project, a file-tree summary and quick-start notes
5. Typical editing loop: `overleaf_list_files → overleaf_read_file → overleaf_edit_file (partial patch, recommended) or overleaf_write_file (full-file rewrite / create) → overleaf_compile`; upload images / PDFs and other binaries from local absolute paths with `overleaf_upload_file`

**What each client preset copies**:

| Client preset | Copied format | Where to put it |
|---|---|---|
| `Claude Code` | One `claude mcp add --transport http ayakaleaf … --header "Authorization: Bearer …"` command | Run it directly in a terminal (not a JSON file) |
| `ChatGPT Codex` | TOML section `[mcp_servers.ayakaleaf]` | Append to `%USERPROFILE%\.codex\config.toml` |
| `ZCode` | JSON with `features.mcp: true` and `mcp.servers` | Merge into `%USERPROFILE%\.zcode\cli\config.json` (or `zcode.json` in the project root) |
| `DevEco Code` | `{"mcp": {"ayakaleaf": …}}` | Merge into the `mcp` node of `deveco.json` |
| `WorkBuddy` | `{"mcpServers": {"ayakaleaf": …}}` | Merge into `mcpServers` in `%USERPROFILE%\.workbuddy\mcp.json` |
| `Antigravity` | `mcpServers` JSON | Merge into project-level `.agent/mcp_config.json` |
| `通用 JSON` (generic JSON) | `mcpServers` JSON | Any HTTP MCP client using `mcpServers` (Cursor, etc.) |

**Tools & behavior notes**:

- **Service tools**: `ayakaleaf_status`, `ayakaleaf_deploy`, `ayakaleaf_start`, `ayakaleaf_stop`, `ayakaleaf_logs`.
- **Project & file tools**: `overleaf_context`, `overleaf_list_projects`, `overleaf_mcp_endpoint`, `overleaf_list_files`, `overleaf_read_file`, plus:
  - `overleaf_edit_file` (**recommended for edits**): applies one or more find-and-replace patches atomically (all-or-nothing) with post-write read-back verification; if a collaborator changed the file so a match fails, it refuses to write anything and tells the agent to re-read
  - `overleaf_write_file`: whole-file replace or create ("last writer wins"); **refuses to overwrite existing binary files**, avoiding text-corrupting images
  - `overleaf_upload_file`: uploads binaries from a local absolute path; **fails if a file with the same name already exists** — to replace an image, delete it in the workbench first or upload to a new path; write text files (`.tex` / `.bib` / `.md`) with `overleaf_write_file` so they go through the editor channel
  - `overleaf_compile`: compiles and returns the log tail, with an optional parameter to also return the generated PDF's local path
- File read/write and compile all run over the single local MCP connection — **no Git-Bridge, no personal access token, no local clone or git** required. Writes use the same channel as editor saves, so the workbench and online collaborators see them live within seconds. No delete tool is exposed (delete / rename in the workbench). Enable Git-Bridge under **Settings → Git sync** for git operations; connect Overleaf's own MCP separately if you also want comments or project settings
- The access token is masked by default (click **Show** to reveal) and **Regenerate** generates a new one — **regenerating requires re-copying the config to every client**. The MCP server runs with the launcher and stops when the launcher closes
- All endpoints are loopback-only and tokens are written only to your own client config — never share or commit them
- ChatGPT web connectors require a public HTTPS URL, so loopback addresses do not work there (Codex CLI / IDE can use the TOML config above directly)

</details>

<details>
<summary><strong>Features and settings</strong></summary>

> ℹ️ **UI label note**: paths under **Settings** use English UI labels (`Ayakaleaf features` group for service settings, `Launcher` group for updates). Top navigation tabs and the Service, Collaboration, Images, Disk maintenance and Template gallery pages currently use fixed Simplified Chinese labels — those are quoted verbatim (in backticks or quotes) below.
### Workbench & Editing

- **Workbench & browser auto sign-in** — Both `打开工作台` (embedded WebView2) and `在浏览器中打开` (open in browser) provision an account and verify session access to the project list, automatically signing in once again if expired. The browser gets a 30-day localhost session cookie via a one-time-token local trampoline and lands directly on the project list — zero password typing
- **Formula highlight sync** — Select LaTeX formula code on the left and the PDF on the right highlights the rendered formula and scrolls to it (reuses Overleaf's built-in SyncTeX)
- **PDF reverse sync** — Click anywhere on the PDF and the editor jumps to the corresponding source line with a flashing highlight (reverse SyncTeX lookup); automatically falls back to the official double-click flow when cross-file lookup fails
- **Error localization** — Compile error logs come with Chinese explanations (the official click-error-to-jump-to-source-line interaction is preserved); Word / Markdown import failures likewise show the reason in Chinese
- **Symbol palette extension** — The built-in symbol palette is expanded to the full LaTeX-Workshop symbol set: 10 Chinese categories, 760+ symbols (merged on top of Overleaf's native ones), searchable by name / keyword / Unicode. Applied automatically when the service starts, no manual steps needed
- **Document import (Pandoc)** — Pandoc 3.x is built into the image and invoked directly inside the Overleaf container (no separate sandbox container needed), so Word / Markdown documents import right from the workbench; failed imports show the reason in Chinese, and oversized documents are blocked automatically. **Settings → Import & citations** shows live Pandoc availability and version (or a prompt to update the runtime image when unavailable)
- **Browser previews and downloads** — The PDF viewer supports range requests. The browser checks the file contents before saving a compiled PDF or project ZIP.

### Templates, Export & Sync

- **Template gallery** — 100 catalog entries across five categories (university theses, general thesis templates, exams, competition reports, journal submissions), with 63 bundled projects, 3 on-demand projects and 66 compiled first-page previews for offline preview, ZIP download or one-click project creation with automatic pdfLaTeX / XeLaTeX selection. Available as a standalone gallery window, via the `本地画廊` button in the workbench / browser navbar, and as a hosted web gallery at `/ayaka-gallery/`. Five built-in templates are imported in the background once the service is ready (skipping existing titles) with no manual toggle or retry UI. See the "Template Gallery" chapter
- **Portable project export** — Downloading a single project from the project list or editor (in a browser or the workbench) produces a portable ZIP by default: uniquely resolvable source and image extensions are completed, cross-platform-unfriendly image paths get short-name copies (originals kept), and `AYAKA-BUILD.txt` build notes are included. Downloading the original ZIP remains one click away. See the "Portable Project Export" chapter
- **Large file uploads** — The server is started with `MAX_UPLOAD_SIZE=10240` (10GB), applied to both nginx `client_max_body_size` and the web upload handler (overriding the image's default 50MB cap), allowing large project ZIPs and attachments
- **Local folder sync** — Two-way automatic sync between projects and local folders: saves from a local editor are pushed up automatically, workbench changes are pulled back automatically; when both sides change the same file, both versions are kept (conflict copies plus an explicit prompt) — never a silent overwrite

### Team & Remote Collaboration

- **LAN sharing (team collaboration)** — The `网络与协作` card on the service page shows a live default access address for teammates so peers on the same LAN can reach your Overleaf with just a browser, register accounts and co-edit in real time; the address refreshes automatically on network changes, and VPN / TUN virtual adapters (Mihomo / Clash, etc.) are excluded automatically. See the "Team Collaboration" chapter
- **Remote collaboration** — EasyTier-based virtual networking on the `协作` tab with side-by-side host and guest panels: the host generates a one-click invite code to expose local Overleaf; remote peers enter the code to join the virtual network and get port forwards automatically, with automatic account provisioning and sign-in (zero input on the full launcher; rejoining with the same invite code reuses the same account) — no public IP or port mapping needed. See the "Remote Collaboration" chapter
- **Lightweight collab clients** — AyakaCollabLite (≤ 50MB, install-free, zero extra runtime dependencies) comes in a Standard and a Rust edition; both support choosing the interface language, automatic login after pairing straight to the project list, hidden-by-default passwords and redacted invite codes in logs. The Standard edition has a rounded-corner UI. See the "Lightweight Collab Client" chapter

### Service & Runtime Management

- **Service console** — Click `开始部署` (Deploy) on the right to deploy the bundled runtime, and `启动 Ayakaleaf` / `停止服务` on the left to start or stop with live progress (the first click works immediately even during status polling). Stack: MongoDB 8.0 + Redis 7 + Overleaf (plus git-bridge when Git-Bridge is enabled), with automatic MongoDB replica-set init and readiness probing. Closing the main window only hides it while workbench, gallery or sync windows are open, and quitting is blocked during disk maintenance
- **Container runtime** — Powered by the container capabilities built into Windows WSL 3.0+ (WSLC), **no Docker Desktop required**; data volumes are standalone vhd files
- **First-run environment guide** — An environment self-check page lists the status of WSL / wslc / .NET with one-click repair; starting or deploying with an unready environment jumps to it automatically
- **Service status page** — Container status, resource usage, compile jobs, disk usage and recent logs all visible on one page, with one-click service restart and disk maintenance
- **Image variants** — The Overleaf main image is split mainly by TeX Live year: 2026 (default, ~3.5GB, curated macro package set), plus the 2025 (~3.3GB) / 2024 (~3.2GB) / 2023 (~3.2GB) / 2022 (~3.0GB) yearly versions for documents depending on older package behavior; a trimmed "High-school" image (~1.7GB, covering the nine high-school subjects plus the Technology electives) is also bundled
- **Image management** — Bundled image tarballs (`runtime/images`, multi-variant main images plus a manifest) are loaded automatically during deployment for the selected variant (skipping already-installed images), idempotently. The top-level `镜像` (Images) tab lets you switch variants, inspect current images, import `.tar` / `.tar.gz` / `.tgz` archives, delete images, and manage offline packages in two separate steps (`核对离线包` check vs. `回收离线包` recycle)
- **Image version management** — The image page shows the image and version currently in use; after importing a newer image package and restarting the service, containers are rebuilt automatically with the new image (data volumes survive across versions). Custom image overrides live under **Settings → Resources & disk → Advanced**
- **Package manager**　Start the service and open `宏包管理`. The installed tab reads the local container offline. Available and All query the online repository. Search by name, description or filename, such as `tikz.sty` for `pgf`. Packages required by others are protected from removal. The launcher records new panel installations in `data/ayakaleaf/tex-packages.txt` and tries to restore missing packages after service startup. Uninstalling removes the corresponding entry. Online installation requires a repository matching the TeX Live year.

### Accounts, Security & Backup

- **Local user system** — Sign up / sign in / multi-user switching (SQLite + PBKDF2), per-user isolated data directories, and a login gate on startup
- **Admin & account linkage** — The first local user automatically becomes a server admin; the Account Center links straight to the admin panel with one-click Ayakaleaf password resets; deleting a local user also cleans up the server account
- **Server account management** — Opened from `账号管理` on the service page: search / disable / re-enable / reset password / grant or revoke admin; collab accounts carry a "Collab" badge showing the peer's display name
- **Portable account isolation** — The account database, credentials and user data all live in the launcher's own folder; copy the whole folder for a fully portable install, and multiple copies never share or collide accounts
- **Local HTTPS certificate export** — The local service uses https with a per-machine leaf certificate limited to localhost (not a CA, so it cannot issue certificates for other sites; legacy root CAs are cleaned up automatically) added to the current user's trusted roots. Use **Export certificate package** on the **Local HTTPS certificate** card in **Settings → Security** (under **Ayakaleaf features**) to export a zip with install / uninstall scripts for other browsers, tools or accounts on this machine
- **Backup & restore** — Each data volume is just a vhd file; one-click snapshots and restores from the top-level `备份` (Backup) tab
- **Full backup** — All data volumes + account credentials + the local user database + launcher settings packed into a single zip with one click, and restored with one click

### Advanced Settings, Appearance & Updates

- **Pro feature parity (six settings pages)** — The **Ayakaleaf features** group in the Settings sidebar is split into six pages: **Import & citations** (Pandoc import, Zotero / Mendeley references side by side), **AI agents (MCP)** (local MCP server and client config), **Git sync** (Git-Bridge git operations + MCP Server, two-way GitHub / GitLab / Gitea sync), **Security** (registration policy: open / domain allowlist / closed, reCAPTCHA, leaked-password checks, local HTTPS certificate export), **Site appearance** (site name / navbar title / header image, interface language) and **Resources & disk** (memory / CPU limits, disk maintenance, image override and custom environment variables for SSO and other pass-through options). Sub-options for Git providers and reCAPTCHA expand on demand; secret fields default to masked password boxes saved on focus loss
- **Multi-language UI** — 18 interface languages bundled with the image, enabled on demand in **Settings → Site appearance** (English fixed to the main port, each other language on consecutive ports, +1 each). Inside the editor (both the workbench WebView2 and external browsers), switch via the **Interface language / 界面语言** dropdown injected at the bottom of **File → Settings → Spelling and language / 拼写和语言** (navigates to the matching port's same path and persists the preference in the workbench); on non-editor pages such as the project list, use the footer language selector
- **Theme colors** — Four built-in theme colors to switch at will — Sky Blue, Totoro Blue, Crash Blue and Campfire Orange (Campfire's signature #E2680C) — adapted to both light and dark modes
- **Lean local build & stability** — Removed telemetry, video background linkage, custom homepages and Minecraft game-directory switching that a local service never uses; broken system fonts that fail to load are skipped and logged instead of interrupting with font-picker error dialogs. Feedback and error-report links point to this repository's Issues (`Ayaka-Leaf-PCL`) instead of upstream PCL issues
- **Online updates** — An auto-update channel built on GitHub Releases: new versions are checked at startup per your settings, downloaded with SHA256 verification and the program files are replaced automatically; can be turned off in Settings. See the "Online Updates" chapter

</details>

## Maintenance and development

<details>
<summary><strong>Updates and disk maintenance</strong></summary>

### Online Updates

Starting with 2.1.0 the launcher ships an online update channel built on GitHub Releases:

- **Behavior**: at startup new versions are checked according to the update mode chosen on **Settings → Updates** (under **Launcher** in the Settings sidebar). On that page the card labels use fixed Chinese text: `启用更新通道` (enable update channel), `更新方式` dropdown (`自动下载并安装` auto download & install / `自动下载并提示更新` auto download & notify / `仅提示有新版本` notify only / `不自动检查` never check automatically), and a `检查更新` button to check manually. Downloads are verified with SHA256 and the program files are replaced automatically
- **Master switch**: unchecking "Enable update channel" stops all update checks and downloads
- **Download acceleration**: downloads prefer the ghfast.top / gh-proxy.com mirrors and fall back to a direct connection when they are unavailable
- **Independent version line**: version numbers are maintained independently for this project and are unrelated to upstream PCL2-CE versions
- **Legacy builds**: 2.0.0 and earlier did not ship the update channel — download the new exe manually once and replace the old file; online updates work from then on. Existing account data and settings survive upgrades

### Disk maintenance

Open the **服务** tab → click the **服务状态** card on the right → **磁盘占用** card to compare Windows VHDX file sizes with filesystem usage inside WSLC. The difference includes metadata and alignment overhead. The actual amount reclaimed appears after compaction. The launcher scans directories on entry or manual refresh and lists offline archives separately.

- Save your work before choosing **Stop and clean**. This interrupts collaboration and compilation. Restart the service manually afterwards. Cleanup requires every container in the session to be stopped. By default it removes build directories and resource caches unchanged for 24 hours and older outputs after 30 minutes. It retains the latest build per project and user, sources, history, databases, certificates and logs.
- In **Settings → Resources & disk → 磁盘维护** (the **Resources & disk** page under **Ayakaleaf features** in the Settings sidebar; card and option labels are fixed Chinese text), adjust retention and warnings. Automatic cleanup on stop is off by default. Compaction on stop is on by default and attempts TRIM before running DiskPart with administrator approval. Overleaf maintains its own cache policy. Warnings start at 20 GiB of virtual disks or below 5 GiB free on the host drive. Use 0 to disable them.
- **Compacting virtual disks** tries TRIM first, releases the WSLC session and calls Windows DiskPart. Administrator approval is required; cancelling UAC still keeps any in-volume space already freed reusable.
- Before migrating, back up your data, stop all containers and close other WSLC clients. Select a private folder on another local NTFS drive. The launcher copies the whole default session (including other stopped containers), checks SHA256 and the image/container/volume inventory, and updates the current user's [WSLC storage path](https://learn.microsoft.com/en-us/windows/wsl/wsl-container-settings). Keep the original until you verify your projects and backups. Changes do not sync back to it.
- **Offline image archives (check and recycle are separate steps)**: on the top-level **镜像** tab, under **离线镜像包**, click **核对离线包** to match local archives against full IDs of loaded images — **no files are moved or deleted**. Only after matches are found does the file list and the **回收离线包…** button appear. Clicking recycle opens a confirmation dialog listing the count, total size, folder path and every filename; files move to the Recycle Bin only after you confirm (space is reclaimed once the Recycle Bin is emptied). In development setups `runtime` may be a junction shared by multiple launchers — the dialog warns about this and recycling affects every copy using that folder. Already-loaded images and running services are unaffected. If images go missing later, the service page automatically shows an "内嵌运行时镜像缺失" card again: restore the archives and click **重新部署** to load missing images from `runtime\images` (skipping built-in tags already loaded, keeping project volumes). To update an existing tag, use **导入镜像** (`.tar` / `.tar.gz` / `.tgz`) on the same page and restart the service to rebuild containers.

</details>

<details>
<summary><strong>Functionality Limitations</strong></summary>

- **Email unavailable**: the local instance has no SMTP configured, so confirmation / password-recovery emails cannot be sent (registration skips email confirmation automatically); if you pick the "domain allowlist" registration policy, activation emails equally cannot be delivered — take this into account before choosing it
- **OAuth callback reachability**: GitHub / GitLab / Gitea / Zotero / Mendeley authorization callbacks require visitors to reach the site address; LAN mode uses the machine's local IP, and authorization may fail when it is not reachable from the public internet
- **Credential safety**: sensitive configuration such as AI keys and OAuth client secrets is stored in the local encrypted configuration store; container rebuild fingerprints only take a SHA256 hash and never log secrets

</details>

<details>
<summary><strong>Embedded Runtime (runtime)</strong></summary>

`runtime\images\` holds the WSLC container image tarballs, loaded automatically by the app during deployment (idempotent — repeated loads have no side effects). Layout:

```
AyakaLauncher.exe
runtime\
└─ images\
   ├─ sharelatex-server-pro-tex2026.tar.gz # Full Overleaf image (TeX Live 2026, ~3.5GB, Pandoc 3.x + curated full macro package set built in)
   ├─ sharelatex-server-pro-hs.tar.gz    # Trimmed "High-school" Overleaf image (~1.7GB, retained macro package set for the nine high-school subjects + Technology electives)
   ├─ sharelatex-server-pro-tex2025.tar.gz # Full Overleaf image, TeX Live 2025 yearly variant (~3.3GB)
   ├─ sharelatex-server-pro-tex2024.tar.gz # Full Overleaf image, TeX Live 2024 yearly variant (~3.2GB)
   ├─ sharelatex-server-pro-tex2023.tar.gz # Full Overleaf image, TeX Live 2023 yearly variant (~3.2GB)
   ├─ sharelatex-server-pro-tex2022.tar.gz # Full Overleaf image, TeX Live 2022 yearly variant (~3.0GB)
   ├─ git-bridge.tar.gz                  # Git-Bridge / MCP service image (~387MB, required — Git operations and third-party sync depend on it)
   ├─ mongo-8.0.tar.gz                   # MongoDB 8.0 (~300MB)
   ├─ redis-7.tar.gz                     # Redis 7 (~42MB)
   ├─ images-manifest.json               # Image manifest (variants, tags, SHA256, build time)
   └─ *.sha256                           # SHA256 checksum files for each image tarball
```

**Multi-variant main images**: the Overleaf main image is split mainly by TeX Live year (2026 / 2025 / 2024 / 2023 / 2022), plus a High-school trimmed variant. Deployment loads the tarball for the selected variant (the unselected variant's tarball is skipped automatically; delete the one you don't use if disk space is tight):

| Variant | Image tarball | Size | Best for |
|---|---|---|---|
| Full (TeX Live 2026, default) | `sharelatex-server-pro-tex2026.tar.gz` | ~3.5GB | Curated full macro package set out of the box, covering Chinese support and common journal / template packages |
| Full (TeX Live 2025) | `sharelatex-server-pro-tex2025.tar.gz` | ~3.3GB | Equivalent to the full variant with TeX Live pinned to 2025; for documents depending on older package behavior |
| Full (TeX Live 2024) | `sharelatex-server-pro-tex2024.tar.gz` | ~3.2GB | Equivalent to the full variant with TeX Live pinned to 2024; for documents depending on older package behavior |
| Full (TeX Live 2023) | `sharelatex-server-pro-tex2023.tar.gz` | ~3.2GB | Equivalent to the full variant with TeX Live pinned to 2023; same as above |
| Full (TeX Live 2022) | `sharelatex-server-pro-tex2022.tar.gz` | ~3.0GB | Equivalent to the full variant with TeX Live pinned to 2022; same as above |
| High-school (trimmed) | `sharelatex-server-pro-hs.tar.gz` | ~1.7GB | Trimmed for the nine high-school subjects (Chinese / Math / English / Physics / Chemistry / Biology / Politics / History / Geography) and the Technology electives (IT / General Technology); missing packages can likewise be topped up online via the service page's "宏包管理" package panel |

All tarballs together weigh about 12.4GB and are **not in the git repository** (excluded by `.gitignore`); neither Releases nor the cloud drives ship a single archive containing every variant anymore. **What is on the cloud drives**: the 5 yearly main images are under `按年份分的镜像` (one folder per year), and the 3 base archives plus manifest are under `通用镜像`; **the High-school `hs` archive is not currently on the cloud drives** — build it yourself or pick a yearly variant (see "Primary download sources (cloud drives)" under "Quick Start"). To rebuild images yourself, the repository ships four TeX Live layer Dockerfiles: `tools/runtime/texlive-packages/Dockerfile` (curated set, the default for the full variant), `tools/runtime/texlive-full/Dockerfile` (scheme-full), `tools/runtime/texlive-hs/Dockerfile` (High-school trimmed) and `tools/runtime/texlive-year/Dockerfile` (yearly variants, year via `--build-arg TEXLIVE_YEAR`), built in one go via `tools/runtime/build-images.ps1` / `build-images.py` (Pandoc layer → TeX Live layer → `wslc save` → SHA256 manifest). Pick any of these ways to get them:

| Method | Applies to | Notes |
|---|---|---|
| Cloud-drive primary source (split by year) | Base archives + 5 yearly main images | From "Primary download sources (cloud drives)" under "Quick Start", download all files in `通用镜像` plus `.tar.gz` / `.sha256` from your chosen `TeXLive<year>` folders, and place them **flat** in `runtime\images\` next to the exe |
| Self-service export via `wslc` | mongo / redis | Standard images: `wslc pull mongo:8.0`, then `wslc save -o runtime\images\mongo-8.0.tar.gz mongo:8.0` (same for redis) |
| This repository's build scripts | Customized sharelatex multi-variant / git-bridge / High-school images | `pwsh tools\runtime\build-images.ps1` (curated set by default; `-Variant hs` High-school; `-Variant 2025` / `2024` / `2023` / `2022` yearly; `-Variant full` scheme-full) |

**Where to put them**: `runtime\` populated **flat** as described above (or from a local all-in-one bundle) goes next to the exe; for source development put the tarballs in the **repository root** `runtime\images\` (junction-mounted into the output directory after building — see the next section). Deployment scans only top-level `*.tar*` files inside `runtime\images\`.

</details>

<a id="development"></a>

<details>
<summary><strong>Local Development</strong></summary>

### Prerequisites

| Dependency | Version | Install |
|---|---|---|
| .NET SDK | 10 | [get.dot.net/10](https://get.dot.net/10) |
| WSL | 3.0+ | Elevated PowerShell: `wsl --install --no-distribution`, then `wsl --update` |
| Container runtime | WSLC | Built into WSL 3.0+, **no Docker Desktop required** |

### Setup

```powershell
# 1. Clone
git clone https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL.git
cd Ayaka-Leaf-PCL

# 2. Place the runtime: put the 4 base image tarballs acquired above at the repository root
#    runtime\images\sharelatex-server-pro-tex2026.tar.gz
#    runtime\images\git-bridge.tar.gz
#    runtime\images\mongo-8.0.tar.gz
#    runtime\images\redis-7.tar.gz
#    (optional variant tarballs: sharelatex-server-pro-hs.tar.gz / sharelatex-server-pro-tex2025.tar.gz / sharelatex-server-pro-tex2024.tar.gz / sharelatex-server-pro-tex2023.tar.gz / sharelatex-server-pro-tex2022.tar.gz)

# 3. Build and run
dotnet run --project "Plain Craft Launcher 2"
```

> 💡 **Getting the dev `runtime` from the cloud drives**: the 4 required archives in the snippet above can be downloaded straight from the cloud share — no full archive needed. Download the 3 base archives (`git-bridge` / `mongo-8.0` / `redis-7`) with their `.sha256` files and `images-manifest.json` from `runtimes/通用镜像/`, and `sharelatex-server-pro-tex2026.tar.gz` with its `.sha256` from `runtimes/按年份分的镜像/TeXLive2026/`, then place them **flat** into **repository-root** `runtime\images\`. Optional yearly variants likewise come from their `TeXLive<year>` folders (the High-school `hs` archive is not on the cloud drives and must be built locally).

You can also open the solution (`Plain Craft Launcher 2.slnx`) in Visual Studio / Rider / VS Code and press F5.

**runtime junction mechanism**: the repository-root `runtime\` folder is where the image tarballs actually live. After each build, the `LinkAyakaleafRuntime` target in the csproj links the output directory `bin\<Configuration>\net10.0-windows\runtime` to it via a directory junction (`dotnet publish` output directories get the same treatment from `LinkAyakaleafRuntimeOnPublish`) — avoiding copying ~12.4GB on every build. The app reads `runtime\images` next to the exe at runtime, so changes to the repository-root `runtime\` take effect on the next launch. Note that recycling offline archives from a shared `runtime` folder on the "镜像" page affects every copy junctioned to the same folder.

**First run**: register a local user and sign in → on the "服务" page click **开始部署** (Deploy) on the right-side deployment card (loads images and initializes the MongoDB replica set automatically) → **启动 Ayakaleaf** on the left → once running click **打开工作台** (workbench) or **在浏览器中打开** (browser). Use `wslc images` to confirm images and `wslc list` to confirm containers (mongo / redis / overleaf; plus the git-bridge container when Git-Bridge is enabled) are all up.

</details>

<details>
<summary><strong>Release & Distribution</strong></summary>

The executable is published on [GitHub Releases](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases); runtime images are fetched from the "Primary download sources (cloud drives)" subsection under "Quick Start" as separate base and per-year archives. **Releases ship the executable and the lightweight collab clients only — the runtime is no longer attached.** Lightweight clients are versioned independently of the main launcher. Attachments:

| Attachment | Description |
|---|---|
| `AyakaLauncher_Release_x64.exe` (+ `.sha256`) | x64 main executable, framework-dependent single file; requires the [.NET 10 Desktop Runtime](https://get.dot.net/10) |
| `AyakaLauncher_Release_arm64.exe` (+ `.sha256`) | ARM64 main executable (lowercase `arm64` in filename); same runtime requirement |
| `AyakaCollabLite_<version>_x64.zip` / `AyakaCollabLite_<version>_arm64.zip` (+ `.sha256`) | Standard lightweight collab client (≤ 50MB); extract fully and run `CollabLite.bat` |
| `AyakaCollabLite-Rust_<version>_x64.zip` / `AyakaCollabLite-Rust_<version>_arm64.zip` (+ `.sha256`) | Rust lightweight collab client (≤ 50MB); extract fully and run `collab-lite.exe` |

> ℹ️ **Publishing channels**: the tag-triggered CI workflow (`.github/workflows/release.yml`) automatically uploads the main executables (x64 / arm64) and the **Rust** lightweight client (x64 / arm64). The **Standard** lightweight client is uploaded alongside it via `python release.py --upload ... --with-collab-lite` or added to the same Release manually by the maintainer. Check the Release page for the exact files attached to a given version.

> Lightweight clients have used separate version numbers since v2.2.9. For the collaboration updates, choose the packages on the v2.2.12 release page.

> 📌 **Runtime note**: on the cloud drives, images live under `runtimes/` split into `通用镜像` (`git-bridge` / `mongo-8.0` / `redis-7` and the manifest) and `按年份分的镜像` (`TeXLive2022`–`TeXLive2026` subfolders), distributed as loose `.tar.gz` archives with `.sha256` files that you flatten into `runtime\images\`. Yearly main images include Pandoc 3.x and Chinese support out of the box. **The High-school trimmed image is not currently on the cloud drives** (build it locally if needed; missing packages on it can be topped up online via `宏包管理`).

### Deployment

1. Download `AyakaLauncher_Release_<platform>.exe` (`<platform>` is `x64` or `arm64`) from GitHub Releases into a clean folder
2. Following "Primary download sources (cloud drives)" under "Quick Start", download all 7 files in `通用镜像` and the `.tar.gz` + `.sha256` from your chosen yearly folder. Create `runtime\images\` next to the exe and place **all of them flat** inside it (you need at least the 4 image archives `git-bridge.tar.gz`, `mongo-8.0.tar.gz`, `redis-7.tar.gz` and `sharelatex-server-pro-tex20XX.tar.gz` for your year)
3. If you downloaded a year other than 2026, select the matching variant on the `镜像` tab first. Run the exe and follow "Quick Start" to finish first-time deployment

### How the runtime is distributed

The runtime images are not in the repository, so a clean CI machine cannot produce them out of thin air. Therefore **Releases do not ship runtime images; they are distributed on the cloud drives as separate base archives and per-year main images** (no monolithic `runtime.7z` on the cloud drives). Running `pwsh release.ps1` / `python release.py` locally still creates `release\runtime.zip` (and a bundle with `-WithBundle`) for local bundles and offline distribution, but it is not uploaded to Releases.

### Why the runtime is not in the repository

A single main image archive is ~3.0–3.6GB (`sharelatex-server-pro`), far beyond GitHub's 100MB per-file limit for regular repositories, so runtime images are kept out of git and out of Release assets, and instead served from cloud drives split into base images and TeX Live years. The `runtime\` folder inside the repository is for local development only and is already ignored by `.gitignore`.

### Local packaging

The packaging script has two equivalent implementations for local packaging (`release.ps1` / `release.py`); pick either:

```powershell
# PowerShell version: build x64 and arm64 separately (omit -Platform to auto-detect host arch)
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform x64
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform arm64
```

```bash
# Python version (requires Python 3.9+, standard library only): x64 and arm64
python release.py --configuration Release --platform x64
python release.py --configuration Release --platform arm64
```

```powershell
# Optional: also produce the all-in-one bundle (use --with-bundle in the Python version)
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform x64 -WithBundle
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform arm64 -WithBundle

# Optional: select a subset of Overleaf variants with -Images (Python: --images) to shrink archives
# Valid values: comma-separated 2026 / hs / 2025 / 2024 / 2023 / 2022, or all (default)
# Note: the 4 base images (including full 2026) must still all be present locally regardless of this filter
pwsh -ExecutionPolicy Bypass -File release.ps1 -Platform x64 -Images 2026,hs

# Optional: build lightweight collab clients along with the release (separate switches per edition)
# Python flags: --with-collab-lite and --with-rust-collab-lite (first build downloads EasyTier online and verifies hashes)
pwsh -ExecutionPolicy Bypass -File release.ps1 -Platform x64 -WithCollabLite -WithRustCollabLite
```

> `runtime.zip` is platform-independent, so an arm64 run only re-packs and overwrites it with identical content. Neither Releases nor the cloud drives distribute this local `runtime.zip` (the cloud drives serve the split `.tar.gz` archives directly); it is for local bundles and offline distribution only.

Before packing, both scripts run these pre-checks in order:
1. A `runtime\` folder must exist at the repository root — otherwise the script aborts with an error asking you to prepare the runtime images first.
2. The four required images — `sharelatex-server-pro-tex2026.tar.gz`, `git-bridge.tar.gz`, `mongo-8.0.tar.gz` and `redis-7.tar.gz` — must all exist under `runtime\images\` (still mandatory even when `-Images` selects other variants). With the current split cloud-drive layout, download the 3 base archives from `通用镜像` and the 2026 main image from `按年份分的镜像/TeXLive2026` before running local packaging, and place them flat into repository-root `runtime\images\`. Any extra yearly variant selected via `-Images` must likewise be downloaded from its `TeXLive<year>` folder first (the `hs` archive is not on the cloud drives — build `sharelatex-server-pro-hs.tar.gz` with the build script before selecting `hs`).

| Artifact | Produced when | Description |
|---|---|---|
| `release\AyakaLauncher_<configuration>_<platform>.exe` | by default | Locally built executable (`<platform>` is `x64` / `arm64`); renamed to `AyakaLauncher_Release_<platform>.exe` when uploaded via `--upload` or CI |
| `release\runtime.zip` | by default | Bundled runtime image archive (filtered by `-Images`), about 12.4GB when full, for local bundles only — not published to Releases |
| `release\AyakaLauncher_<version>_<configuration>_<platform>.zip` | with `-WithBundle` / `--with-bundle` | exe plus runtime all-in-one bundle (filtered by `-Images`), about 12.4GB when full, for offline distribution |
| `release\AyakaCollabLite_<version>_<platform>.zip` (+ `.sha256`) | verified if present / built first with `-WithCollabLite` (`--with-collab-lite`) | Standard lightweight collab client package (≤ 50MB) |
| `release\AyakaCollabLite-Rust_<version>_<platform>.zip` (+ `.sha256`) | verified if present / built first with `-WithRustCollabLite` (`--with-rust-collab-lite`) | Rust lightweight collab client package (≤ 50MB) |
| `dist\AyakaLauncher.exe` | auto-synced when `dist\` exists | The day-to-day local run directory (runtime junction-mounted) gets refreshed on every release; skipped with a warning if the launcher is currently running |

**Uploading a GitHub Release (Python version)**: `release.py` additionally supports `--upload` (requires an authenticated [GitHub CLI `gh`](https://cli.github.com/); if `gh` is not found it prints a complete manual upload list instead). It builds the executable per platform in `--platform` (comma-separated, e.g. `x64,arm64`), names it `AyakaLauncher_Release_<platform>.exe`, generates SHA256 files, and attaches the existing or requested lightweight client packages (`--upload` does not upload `runtime.zip` or bundles):

```powershell
python release.py --upload --platform x64,arm64 --tag v2.2.12 --notes-file .github/release-notes/v2.2.12.md --with-collab-lite --with-rust-collab-lite
```

Packaging uses only standard libraries (PowerShell's `System.IO.Compression` / Python's `zipfile`), no third-party dependencies. Day-to-day local runs need no packaging: `dist\` and the build output directory already link `runtime` through junctions.

</details>

## License and acknowledgements

- `Plain Craft Launcher 2/` is licensed under the [upstream custom license](Plain%20Craft%20Launcher%202/LICENCE)
- All other directories are licensed under the [Apache License 2.0](LICENSE)

<details>
<summary><strong>Acknowledgements</strong></summary>

- [PCL Community Edition](https://github.com/PCL-Community/PCL-CE) — UI framework and engineering foundation
- [Meloong-Git/PCL](https://github.com/Meloong-Git/PCL) — the upstream original project
- [Overleaf](https://github.com/overleaf/overleaf) — the bundled collaborative LaTeX service
- [Ayakaleaf](https://github.com/ayaka-notes/ayakaleaf-pro) — the upstream customized Overleaf server; the server source of this project's bundled runtime and workbench
- [Campfire](https://github.com/Xocio/Campfire) — design reference for the remote / cross-network collaboration scheme and the "Campfire Orange" theme color
- [LaTeX-Workshop](https://github.com/James-Yu/LaTeX-Workshop) — the source of the full symbol set adopted by the symbol palette extension

</details>
