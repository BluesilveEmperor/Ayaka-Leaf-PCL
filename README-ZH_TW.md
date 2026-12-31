<h1 align="center">
  <img src=".github/readme/banner.svg" width="100%" alt="AyakaLauncher · LaTeX for Windows">
</h1>

<p align="center">
  <a href="README.md">简体中文</a> &nbsp;·&nbsp; <a href="README-EN.md">English</a> &nbsp;·&nbsp; <strong>繁體中文</strong>
</p>

<p align="center">
  在 Windows 上執行自己的 Overleaf 服務，撰寫 LaTeX、預覽 PDF，與隊友即時協作。
</p>

<p align="center">
  <a href="#quick-start">本機部署</a> &nbsp;·&nbsp; <a href="#remote-collab">加入協作</a> &nbsp;·&nbsp; <a href="#project-export">PDF 與 ZIP</a> &nbsp;·&nbsp; <a href="#guides">使用指南</a>
</p>

## 下載 &nbsp; [v2.2.12](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/tag/v2.2.12)

| Windows 用戶端 | x64 | ARM64 |
| --- | :---: | :---: |
| **AyakaLauncher** · 本機寫作與房主部署 | [EXE](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaLauncher_Release_x64.exe) | [EXE](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaLauncher_Release_arm64.exe) |
| **AyakaCollabLite** · [遠端加入](#collab-lite)（Rust 輕量版） | [ZIP](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaCollabLite-Rust_1.4.0_x64.zip) | [ZIP](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/download/v2.2.12/AyakaCollabLite-Rust_1.4.0_arm64.zip) |

**首次部署**還需下載[執行環境映像檔](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd)（提取碼 `Lkmd`，約 4.5 GB）。<br>
**同一區域網路**的隊友直接用瀏覽器開啟房主提供的網址。

> **v2.2.12** · 本地同步支援逐段合併與草稿 PDF 試編譯。隊友可在編輯器查看同步活動。房主更新後請重新啟動服務，舊版輕量端請手動升級至 1.4.0。[更新說明](.github/release-notes/v2.2.12.md)

<a id="quick-start"></a>

## 本機部署

建議使用 Windows 10 21H2 以上版本或 Windows 11。只加入協作的隊友可[略過部署](#remote-collab)。

1. **準備環境**。安裝與啟動器架構一致的 [.NET 10 Desktop Runtime](https://get.dot.net/10)。在系統管理員 PowerShell 中依序執行以下命令，確認 WSL 版本為 3.0 或更新版本。

   ```powershell
   wsl --install --no-distribution
   wsl --update
   ```

2. **下載映像檔**。在網盤的 `runtimes/` 下，下載 `通用镜像` 中的 7 個檔案，再從 `按年份分的镜像` 中選一個年份，下載其中的 2 個檔案。預設選 `TeXLive2026`。

3. **放置檔案**。在啟動器 EXE 旁建立 `runtime\images\`，將 9 個檔案直接放進去，保留 `.tar.gz` 壓縮格式，不要包含年份子資料夾。

4. **開啟工作台**。執行啟動器，註冊本機帳號並登入。若選了其他年份，先在「映像檔」頁切換年份。進入「服務」頁，依序點選「開始部署」→「啟動 Ayakaleaf」→「開啟工作台」。

<details>
<summary><strong>映像檔目錄範例、驗證與備用下載</strong></summary>

### 主下載源（網盤）

執行環境映像檔透過**百度網盤**分享分發。**目前網盤已改為「通用基礎映像 + 按 TeX Live 年份拆分的主映像」散裝 `.tar.gz` 檔案（附同名 `.sha256`）**，不再按啟動器版本建立資料夾，也不再提供單一整包 `runtime.7z`（如分享頁檔案同步有延遲，以頁面實際內容為準）：

分享連結：[Ayaka-Leaf-PCL（百度網盤，提取碼 `Lkmd`）](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd)

**分享頁目錄結構**（位於分享根目錄 `Ayaka-Leaf-PCL/` 下的 `runtimes/` 中，目錄名在網盤上為簡體中文顯示）：

```
runtimes/
├─ 通用镜像/                                # 所有年份共用，只需下載一次（合計約 730MB）
│  ├─ git-bridge.tar.gz + .sha256          # 約 387MB，Git-Bridge / 三方同步基礎包
│  ├─ mongo-8.0.tar.gz + .sha256           # 約 300MB，MongoDB 8.0
│  ├─ redis-7.tar.gz + .sha256             # 約 42MB，Redis 7
│  └─ images-manifest.json                 # 映像清單（離線包核對與打包校驗用）
└─ 按年份分的镜像/                            # 按 TeX Live 年份任選，一年一個目錄
   ├─ TeXLive2026/  → sharelatex-server-pro-tex2026.tar.gz + .sha256（約 3.5GB，預設推薦）
   ├─ TeXLive2025/  → sharelatex-server-pro-tex2025.tar.gz + .sha256（約 3.3GB）
   ├─ TeXLive2024/  → sharelatex-server-pro-tex2024.tar.gz + .sha256（約 3.2GB）
   ├─ TeXLive2023/  → sharelatex-server-pro-tex2023.tar.gz + .sha256（約 3.2GB）
   └─ TeXLive2022/  → sharelatex-server-pro-tex2022.tar.gz + .sha256（約 3.0GB）
```

（分享根目錄另有 `Launcher/` 目錄用於備用主程式，以及歷史遺留說明空目錄，均可按需略過。）

**下載與擺放步驟（關鍵：平鋪到 `runtime\images\`）**：

1. **下載通用映像**：進入 `runtimes/通用镜像/`（介面目錄名 `通用镜像`），下載裡面**全部 7 個檔案**（3 個基礎 `.tar.gz` + 3 個 `.sha256` + `images-manifest.json`）。
2. **下載所選年份主映像**：進入 `runtimes/按年份分的镜像/TeXLive<年份>/` 下載該目錄內的 `.tar.gz` 與同名 `.sha256` 兩個檔案。最省心選 **`TeXLive2026`**（對應啟動器預設變體）；依賴舊版巨集套件行為可選 2025 / 2024 / 2023 / 2022，想保留多個年份也可多下幾個目錄。
3. **合併平鋪**：在 exe 同級新建 `runtime\images\`，把上面下載的所有檔案**直接放進這一層目錄**（不要放進 `通用镜像` 或 `TeXLive20XX` 子資料夾）。以只下載 2026 為例，本地結構如下：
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
4. **與變體選擇對應**：啟動器部署時只載入目前選中的 Overleaf 變體包，多下的未選中年份會自動略過；部署前確認「映像」頁的變體年份與 `runtime\images\` 裡已有的 `sharelatex-server-pro-tex20XX.tar.gz` 一致（選 2026 時無需改動預設設定）。

**注意事項**：

- **網盤暫不含「高中版（精簡）」映像檔包**：網盤目前沒有 `sharelatex-server-pro-hs.tar.gz`。若選中「高中版（精簡）」而本地沒有該包，「開始部署」會報錯提示缺少變體映像包，改選已下載的年份變體即可；確需高中版時可用 `pwsh tools\runtime\build-images.ps1 -Variant hs` 自行建置後放進 `runtime\images\`。
- **`.sha256` 與 `.tar.gz` 成對平鋪**：載入每個映像前會自動核對同名 `.sha256`（將 `.tar.gz` 副檔名替換為 `.sha256` 命名），校驗不一致會拒絕載入。
- 執行環境映像已**不再與啟動器版本目錄綁定**：更新啟動器後一般沿用現有 `runtime\images\` 即可，除非需要新映像特性再補下對應包並重新啟動服務（資料卷保留）。

### 備用下載：主程式（網盤）

GitHub Releases 是主程式的**主渠道**；GitHub 下載不便時，可從**百度網盤**（與執行環境映像同一個分享，提取碼 `Lkmd`）取得主程式備用檔案 `AyakaLauncher_Release_x64.exe` / `AyakaLauncher_Release_arm64.exe`：

[Ayaka-Leaf-PCL —— 百度網盤分享](https://pan.baidu.com/s/1-vdI5bpj666vci9EbFvvHw?pwd=Lkmd)
> 📁 **存放位置**：主程式備用檔案放在分享根目錄 `Ayaka-Leaf-PCL/Launcher/` 下（已不再按啟動器版本分子資料夾）。**以該目錄實際檔案為準**——若 `Launcher/` 為空或尚未上傳目前版本，請直接使用 GitHub Releases 下載主程式，再按上方「主下載源（網盤）」從 `runtimes/` 取映像即可（主程式與網盤執行環境映像之間不再要求同版本目錄對應）。

</details>

<details>
<summary><strong>系統相容性與首次部署檢查</strong></summary>

| 作業系統 | 支援情況 | 環境需求 |
|---|---|---|
| Windows 10 21H2+ / Windows 11 (x64 / ARM64) | ✅ 完整支援 | [.NET 10 Desktop Runtime](https://get.dot.net/10)（架構與主程式一致）+ WSL 3.0+ |
| Windows 10 1809 - 21H2 | ⚠️ 需手動升級 WSL 至 3.0+ | 同上 |
| Windows 7 / 8 / 8.1 | ❌ 不支援 | / |
| macOS / Linux | ❌ 不支援 | WPF、WebView2 與 WSLC 容器皆為 Windows 專屬 |

在「服務」頁依序操作：
- 首次使用在右側「部署內嵌執行環境」卡片（介面顯示「部署内嵌运行时」）點擊「**開始部署**」（自動載入映像檔、初始化 MongoDB 複本集；若環境未就緒會自動跳轉「環境自檢」頁，一鍵修復後回來繼續部署。若下載的不是 2026 年度主映像，先在「映像」頁把執行環境映像變體切到對應年份再點部署）
- 點擊左側「**啟動 Ayakaleaf**」（即時顯示啟動進度，服務就緒自動探測）
- 狀態變為「執行中」（介面顯示「运行中」）後點擊「**打開工作台**」（內嵌 WebView2）或「**在瀏覽器中打開**」（系統預設瀏覽器免登，30 天保持登入）——兩者都會先驗證會話並在過期時自動重新登入一次，直達專案列表（預設連接埠 `8080`，啟用本地 https 時走 https，連接埠可設定）

> ⚠️ `runtime\` 是容器映像檔執行環境，必須與 exe 保持**同級、不可拆分或改名**。exe 本身不含映像檔，缺少 `runtime\images\` 時無法部署服務。

</details>

<a id="remote-collab"></a>

## 加入協作

<a id="collab-lite"></a>

1. **房主傳送邀請碼**。啟動服務，進入「協作 → 我是房主」，點選「開啟協作」，私下將邀請碼傳給隊友。
2. **隊友加入**。完整解壓縮 Rust 輕量版，保留 `easytier\` 資料夾，執行 `collab-lite.exe`。貼上邀請碼，點選「加入協作」。連線成功後點選「開啟協作頁面」。

**輕量版更新**　從 1.4.0 起，Rust 和 PowerShell 版啟動時會透過啟動器的 GitHub Releases 穩定通道檢查更新。中斷協作後，點選標題列的「更新至 …」即可驗證、安裝並重新啟動。更新會保留裝置識別碼及配對帳號。舊版首次升級需要手動下載對應的 ZIP。

**協作巨集套件管理**　房主更新啟動器、重新啟動服務並開啟協作後，透過輕量版或完整啟動器加入的線上隊友，可在房主直接授予編輯權限的專案中點選編輯器頂端的「宏包管理」。安裝及移除會影響房主服務中的所有專案。房主可在「协作 → 我是房主 → 查看宏包操作记录」查閱帳號、專案、時間、操作及結果，記錄儲存在 `data/ayakaleaf/collab-packages.log`。

<a id="share-project"></a>

**隊友登入後只看到「Welcome to Ayakaleaf」？** 邀請碼讓隊友連上房主的服務。要開啟現有專案，還需要房主傳送專案邀請。

1. **房主**在「協作 → 網路成員」中核對隊友的 IP 和協作信箱，點選該列的「複製郵箱」。
2. **房主**開啟目標專案，點選「分享」（Share），貼上信箱，選擇檢視或編輯權限並傳送邀請。
3. **隊友**重新整理專案清單並接受邀請，開啟共享專案。

<details>
<summary><strong>找不到隊友的電子郵件地址，或輕量版配對失敗</strong></summary>

若沒有「複製郵箱」按鈕，請確認雙方使用支援此功能的版本。若使用舊版用戶端或長名稱無法唯一比對，隊友可從輕量端的「協作帳號」複製信箱給房主。協作網路內的其他成員也能看到信箱識別資訊。

[v2.2.12 的發佈附件](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases/tag/v2.2.12)提供 Rust 輕量端 `1.4.0`，支援 x64 和 ARM64。輕量端獨立編號，下載時請核對發佈頁面與系統架構。

**兩個版本怎麼選**

| 版本 | 啟動方式 | 執行需求 | 介面與特點 | 安裝包名（附 `.sha256`） |
|---|---|---|---|---|
| 標準版（PowerShell） | 完整解壓縮後雙擊 `CollabLite.bat`（保持 `easytier\` 子目錄與 bat 同級，勿單獨拷出 bat） | Windows 內建 PowerShell 5.1 + WinForms，零額外執行環境 | 圓角卡片與按鈕、圓角語言下拉選單；密碼切換視窗或複製後自動再次隱藏 | `AyakaCollabLite_<版本>_x64.zip` / `_arm64.zip` |
| Rust 版 | 完整解壓縮後雙擊 `collab-lite.exe`（保持 `easytier\` 子目錄與 exe 同級） | 原生可執行檔（egui 介面），無需 .NET 或 PowerShell | 體積小巧、啟動直接；已修復「重試配對」未重新進入配對流程的問題 | `AyakaCollabLite-Rust_<版本>_x64.zip` / `_arm64.zip` |

兩版均提供 x64 和 arm64 套件，**務必完整解壓縮**後再執行，無須安裝完整啟動器。

**使用流程**

1. 貼上房主邀請碼，選填顯示名稱（留空預設 `guest`），點擊「加入協作」。程式自動組網、尋找房主並建立連接埠轉發，隨後自動建立協作帳號並配對登入。
2. 連線成功後在下拉列表中選擇房主已啟用的介面語言，點擊「開啟協作頁面」——配對成功後瀏覽器即以登入狀態直達專案列表（開啟前會驗證會話有效性）。需要手動登入時，可分別複製電子郵件和密碼（密碼預設隱藏）。
3. 配對失敗時，展開「連線記錄」查看原因，點選「重試配對」。修改顯示名稱後重試可能會重新組網。
4. 會話過期時可斷開後重新加入，也可複製電子郵件與密碼在瀏覽器手動登入。
5. 登入後找不到房主的專案？請依照[分享現有專案](#share-project)接受邀請。

**安全細節**

- 密碼預設隱藏（標準版在切換視窗或複製密碼後也會自動恢復隱藏）。
- 連線記錄不再顯示完整邀請碼，截圖或分享日誌時更不容易洩露網路金鑰。

**與完整啟動器互用**

與完整啟動器的協作功能互相相容：房主用完整啟動器「開啟協作」，隊友任選完整啟動器「加入協作」或任一輕量用戶端加入，組網參數與協作帳號規則一致（同一台機器重複加入同一邀請碼重用同一帳號，憑據經 DPAPI 加密儲存在本機 `collab-accounts` 目錄）。

</details>

<details>
<summary><strong>完整啟動器組網、隱私設定與中繼節點</strong></summary>

異地隊友無需公網 IP 或連接埠映射，憑邀請碼即可加入你的 Overleaf 服務一起協作。虛擬網路基於 [EasyTier](https://github.com/EasyTier/EasyTier)（Apache-2.0）；首次使用時自動從官方發佈渠道下載協作元件，無需手動安裝。「協作」頁將「我是房主」與「我是隊友」兩個入口並排顯示，進入連線後自動切換為對應的進度與轉發面板。

**房主**

1. 在「服務」頁啟動服務後進入「協作」頁，在「我是房主」欄點擊「開啟協作」
2. 點擊「複製邀請碼」，把產生的邀請碼（格式 `A/XXXX-XXXX-XXXX-XXXX`）發給隊友
3. 等待隊友加入；頁面上方「網路成員」區即時顯示連線狀態，成員列表自動重新整理，逐個顯示各成員的連線方式（直連 / 中繼）與延遲
4. 隊友加入後會自動建立協作帳號（在「帳戶中心」——由服務頁左側「帳戶」按鈕進入——帶「協作」標記、顯示隊友的顯示名稱），可像一般帳號一樣停用、重設密碼或刪除

**隊友**

1. 開啟本啟動器進入「協作」頁，在「我是隊友」欄貼上邀請碼（直接貼上包含邀請碼的整段文字也可以，會自動識別其中生效的邀請碼），可選填寫顯示名稱（預設本機使用者名稱，用於產生協作帳號），點擊「加入協作」
2. 加入過程全自動：連線公共節點 → 尋找房主 → 按房主啟用的介面語言逐個建立本機連接埠轉發（本機沿用房主同連接埠號，被占用時自動改用空閒連接埠）
3. 加入成功後頁面切換為轉發區並列出各語言的存取位址（如 `简体中文：http://localhost:8081`）；點擊「開啟工作台」進入房主的服務（可在房主已啟用的介面語言之間切換），也可以直接用瀏覽器開啟列出的位址
4. 協作帳號自動配對：加入後啟動器自動建立協作帳號並完成登入（免註冊，嚴格校驗登入跳轉至專案列表並取得有效會話 Cookie 才算成功），「開啟工作台」即以登入狀態進入，可與房主即時協同編輯；同一邀請碼重複加入會重用同一帳號，不會重複開戶。配對失敗時轉發仍可用，頁面會給出中文原因並可點擊「重試配對」一鍵重試

**雙方通用**

- 協作會話切頁不中斷；「停止協作」隨時可斷開，啟動器退出時自動清理網路元件
- 房主停止協作後，所有隊友立即失去存取
- 若長時間停留在連線公共節點的階段，通常是網路受限打不通內建節點，可設定自訂中繼節點（見下）

**隱私與安全**

- 流量端對端加密，公共中繼節點只轉發密文、無法解密內容；能直連時優先 P2P 直連，中繼僅作備援
- 房主側白名單僅開放 Overleaf 服務連接埠，本機其他連接埠對隊友不可達
- 邀請碼即網路金鑰（16 位、含校驗位防輸入錯誤），請勿公開分享；若有洩露，房主停止協作後重新「開啟協作」會產生新邀請碼，舊邀請碼隨之作廢
- 支援「隱藏 IP」（雙方互不可見虛擬 IP）、「僅直連」（停用中繼備援）等進階選項（`AyakaleafCollab*` 設定項）

**網路節點**

預設自動連線 5 個社群公共中繼節點；網路受限時可設定自訂節點（`tcp://` / `udp://` / `wss://` / `https://` 格式，多個以逗號分隔，附加在內建節點之後）。

</details>

<details>
<summary><strong>團隊協作（區域網路共享）</strong></summary>

同一區域網路的隊友用瀏覽器即可存取你的 Overleaf 服務、註冊帳號（取決於註冊策略）並即時協同編輯。

**房主（你）**

1. 在「服務」頁啟動服務
2. 在「服務」頁右側「網路與協作」（介面顯示「网络与协作」）卡片勾選「允許區域網路存取」（介面顯示「允许局域网访问」），卡片隨即顯示預設存取位址（隊友存取位址，如 `http://192.168.1.100:8080`；啟用簡體中文介面時會一併顯示簡體中文連接埠位址）
3. 重新啟動服務使開關生效（該開關修改後需重新啟動服務；隊友註冊權限請在「設定 → 註冊與安全」中設定，若希望隊友自助註冊請確認註冊策略為「開放」）
4. 把顯示的存取位址發給同一區域網路的隊友

**隊友**

1. 在同一區域網路的任意裝置（電腦 / 平板 / 手機均可）用瀏覽器開啟房主分享的位址
2. 首次存取點擊註冊建立帳號（或登入既有帳號）
3. 之後即可建立 / 加入專案，與房主及其他隊友即時協同編輯

**說明**

- 位址取房主電腦的區域網路 IP，網路切換（Wi-Fi ↔ 熱點等）後自動重新整理；已自動排除 VPN / TUN 虛擬網卡（Mihomo / Clash 等），不會誤顯示代理網卡 IP
- 關閉開關並重新啟動服務後，服務恢復為僅本機可存取
- 隊友共享房主的服務與專案空間，人數上限取決於房主電腦效能

</details>

<a id="project-export"></a>

## 下載 PDF 與匯出專案 ZIP

**下載 PDF**：編譯成功後，點選預覽區的下載按鈕，或在編輯器中選擇 **File → Download → Download as PDF**。

**匯出原始碼 ZIP**：在專案清單點選下載，或在編輯器選擇 **File → Download → Download as source (.zip)**。單一專案預設匯出為 `專案名稱-portable.zip`，工作台與外部瀏覽器均支援。批次下載、歷史版本、本機同步與 MCP 讀寫保留原始內容。

<details>
<summary><strong>可攜式 ZIP 的路徑處理、原始下載與本機編譯</strong></summary>

- **自動適配引用**：
  - 為可唯一確認的 `\input` / `\includegraphics` 等靜態引用補全 `.tex` 或圖片副檔名（含子目錄相對路徑解析）；註解、`verbatim` / `lstlisting` 環境、巨集產生的動態路徑與自訂 `\graphicspath` 均保持原樣不猜測。
  - 非 ASCII（如中文檔名）或長度超過 100 字元的圖片路徑，自動產生 `ayaka-img-1.png` 形式的短檔名副本供引用替換使用，**原圖片檔案一併保留**在包內，巨集或腳本引用原路徑仍可運作。同名多格式、重名歧義時不做猜測。
- **附 `AYAKA-BUILD.txt`**：記錄主檔案候選（含 `\documentclass` 的檔案）、已調整的引用數、短檔名映射，以及未能靜態確認、已保留原寫法需結合編譯日誌人工核對的路徑清單（若包內已有同名檔案則不覆蓋）。
- **隨時下載原始 ZIP**：匯出完成後右下角彈出提示卡片，16 秒內可點擊「下载原始 ZIP」取得伺服器端未改動的原包。若專案過大或無法靜態整理（如壓縮包超 256MB、原始碼過大或非 UTF-8 編碼等），會自動回退儲存原始 ZIP 並給出說明。原伺服器端專案始終保持不變。
- **正確解壓編譯**：請**完整解壓到較短的目錄路徑並保留子目錄結構**，不要直接在壓縮包內雙擊 `.tex`；將編輯器工作目錄設為解壓根目錄，使用與專案一致的 TeX 引擎與巨集套件從根目錄編譯。
- **升級後生效**：更新啟動器後，已開啟的專案頁面需重新整理；透過新版啟動器重新點擊「在浏览器中打开」或「打开工作台」進入即可載入新版匯出腳本。

</details>

<a id="guides"></a>

## 使用指南

從範本建立專案，或匯入 Word 和 Markdown。編譯後，選取公式即可在 PDF 中查看對應位置，按一下 PDF 也能跳回原始碼。

[本機資料夾同步](#folder-sync) · [AI 接入](#agent-mcp) · [本機開發與打包](#development)

<details>
<summary><strong>範本畫廊</strong></summary>

啟動器提供三種方式瀏覽範本，資料同源、自動維護：

- **獨立畫廊視窗**：在「服務」頁右側點擊「LaTeX 模板画廊」條目，或在**工作台 / 外部瀏覽器專案列表頂欄點擊「本地畫廊」（介面顯示「本地画廊」）按鈕**（工作台內點擊直接彈出獨立視窗；外部瀏覽器中點擊在新分頁開啟網頁畫廊）。收錄 100 個範本條目，分為**高校論文、通用學位論文、教學考試、競賽報告、期刊投稿**五類，可按分類、學位層次（本科 / 碩士 / 博士 / 通用）、學科 / 出版社 / 版式與取得方式（本地可用 / 按需下載 / 上游下載 / 查看來源）篩選和搜尋。其中 **63 套內建原始碼，3 套按需下載**。麗水學院本科、新疆師範大學本科和碩士範本在首次建立或下載時從 GitHub 取得，依固定版本驗證並快取。66 套均可離線預覽，可下載 ZIP 保存到本機，或在服務執行時點擊「用此模板新建」一鍵建立專案（自動設定 pdfLaTeX / XeLaTeX 編譯器）並直接在工作台中開啟；其他條目提供上游下載或來源連結。視窗內還可一鍵進入「工作台畫廊」（伺服器端範本庫頁）。若 WebView2 初始化失敗，視窗會自動提供「保存独立画廊（HTML）」，匯出單檔離線畫廊用瀏覽器開啟搜尋、預覽與下載。
- **分享你維護的範本**　畫廊已收錄 [LaTeX-Templates-Collected](https://github.com/BluesilveEmperor/LaTeX-Templates-Collected) 中的麗水學院學士範本，以及新疆師範大學學士和碩士論文範本。歡迎在 [Issues](https://github.com/BluesilveEmperor/LaTeX-Templates-Collected/issues/new) 推薦你維護的範本，附上專案連結、適用範圍、編譯方式和使用授權，也可以直接提交 Pull Request。高校範本詳情區分畫廊自編範例與文件類別上游，從儲存庫收錄的範本則註明版本和來源。
- **瀏覽器網頁畫廊（`/ayaka-gallery/`）**：服務自動在伺服器端託管唯讀靜態畫廊網站並注入頂欄入口，無需開啟啟動器即可在瀏覽器裡瀏覽、預覽和下載本地範本 ZIP；已登入站點時同樣可以直接「用此模板新建」並自動設定編譯器。服務啟動時以及每次從啟動器開啟瀏覽器 / 工作台前都會自動檢查並補齊畫廊網站與腳本（更新啟動器後即使容器未重新啟動，開啟一次入口也會自動補齊）。
- **伺服器端內建範本自動匯入**：範本畫廊從首次啟動服務起自動啟用（無手動開關、強制更新或失敗重試入口）。服務就緒後會在背景匯入 5 個內建範本，已有的同名範本自動略過；登入站點後在工作台「模板库」（`/templates`）或 Overleaf 新建專案頁即可使用。

</details>

<details>
<summary><strong>編輯器聯動</strong></summary>

在工作台裡用滑鼠選取一段公式程式碼，右側 PDF 會自動跳到公式渲染位置並高亮，不必再點工具列的 Sync to PDF：

- 支援 `$…$`、`$$…$$`、`\(…\)`、`\[…\]`，以及 `equation`、`align`、`gather`、`multline`、`split`、`cases`、`matrix` 等 `\begin{}` 環境
- 只對公式選取生效；選取一般文字、複製貼上不受影響
- 右側需已成功編譯出 PDF 才會觸發（未編譯時靜默略過，不彈錯誤提示）
- 高亮框來自 SyncTeX 記錄的位置，經本機幾何消歧與墨跡掃描校正，多行環境、多欄排版下也能框住實際內容

</details>

<a id="folder-sync"></a>

<details>
<summary><strong>本地資料夾同步（雙向）</strong></summary>

把 Ayakaleaf 專案與本地資料夾建立雙向同步，實現「本地編輯 + Overleaf 編譯」混合工作流程：

1. 在啟動器「服務」頁開啟「本地同步管理」，選擇要綁定的專案
2. 按下綁定按鈕，選擇本地資料夾（建議空資料夾）並確認
3. 綁定完成後首輪同步自動把專案內容拉到本地；此後雙向自動同步：
   - **本地 → 工作台**：本地編輯器（VS Code / TeXstudio / 記事本等）儲存檔案後自動推送到伺服器端，已連線的協作者會即時看到更新
   - **工作台 → 本地**：工作台中的修改（含協作者編輯）自動拉回本地資料夾
   - 本地監聽為準即時（約 1.5 秒防抖），遠端輪詢週期 30 秒；服務未啟動時自動略過，服務恢復後自動續傳

**衝突規則（絕不靜默覆蓋）**：同一檔案雙端都修改且內容不同時，以遠端為目前版本落盤，本地修改儲存為衝突副本 `名稱.conflict-YYYYMMDD-HHMMSS.副檔名`，並彈出明確提示——雙方版本都保留，由你決定保留哪份。

- 在綁定列開啟「冲突与活动」可查閱最近 500 筆本機紀錄。文字衝突可對照共同版本、本地副本與協作版本，逐段選擇、儲存草稿或試編譯 PDF。若隊友又儲存了修改，提交前須重新對照。原始副本會保留。
- 編輯器工具列的「同步活动」顯示已提交的變更及歷史作者。唯讀成員可以對照文字並將草稿儲存在瀏覽器目前的分頁，具編輯權限的成員提交時會重新檢查權限及文件版本。
- 房主以新版啟動器重新啟動服務後，重新整理編輯器即可使用。草稿、共同版本與本機紀錄儲存在 %LOCALAPPDATA%\Ayakaleaf\Sync，解除綁定後仍保留。試編譯使用本機暫存目錄，不更新協作專案。

**綁定管理**：管理視窗內可對每個綁定執行「立即同步」「暫停 / 恢復」「開啟資料夾」「解除綁定」；解除綁定只停止自動同步，本地檔案與清單均保留。綁定設定隨啟動器持久化，重新啟動後自動恢復監聽。

**v1 範圍限制**（後續版本演進）：

- 刪除 / 重新命名不自動傳播：本地刪除的檔案遠端保留，遠端刪除的檔案本地保留
- 已存在二進位檔案（如圖片）的修改不支援推送（請在工作台內替換），新增二進位檔案可正常上傳
- 編譯產物與臨時檔案（`.aux` / `.log` / `.synctex.gz` 等）自動排除，不會同步到工作台

</details>

<a id="agent-mcp"></a>

<details>
<summary><strong>AI Agent 接入（MCP）</strong></summary>

把本機 Ayakaleaf 曝露給本機 AI 編碼助理。僅憑啟動器本機 MCP **一個連線**（設定中只含一個名為 `ayakaleaf` 的 MCP 伺服器，不含 Overleaf 個人存取權杖），agent 即可部署、啟停和檢查服務與日誌，並在專案內列出、讀取、局部修補或整檔寫入原始碼、上傳二進位附件和觸發編譯：

1. 進入「設定 → AI 接入 (MCP)」（左側「Ayakaleaf 功能」群組）：在「本機 MCP 服務」卡片勾選「**啟用服務**」（預設連接埠 `8090`，僅監聽 `127.0.0.1` 回環位址，端點為 `http://127.0.0.1:8090/mcp`，Bearer 權杖驗證；點「複製位址」可複製端點 URL）
2. 啟動服務後點擊「重新整理」，在「預設專案」下拉選單選擇**預設專案**（專案工具的 `project_id` 可省略，預設作用於該專案；也可選「每次指定專案」，要求每次呼叫明確傳入專案 ID）
3. 在「用戶端設定」卡片的「用戶端」下拉選單選擇你的用戶端（`ChatGPT Codex` / `Claude Code` / `DevEco Code` / `ZCode` / `WorkBuddy` / `Antigravity` / `通用 JSON`），點擊「**複製設定**」，貼上或合併到對應位置（**複製後頁面會自動重新隱藏權杖明文**）
4. 重新啟動用戶端（Claude Code 為在終端執行命令）。agent 連線後先呼叫一次 `overleaf_context`，即可取得服務狀態、預設專案、檔案樹概要與上手說明
5. 典型編輯閉環：`overleaf_list_files → overleaf_read_file → overleaf_edit_file（局部修改，推薦）或 overleaf_write_file（整檔重寫 / 新建）→ overleaf_compile`；圖片 / PDF 等二進位檔案用 `overleaf_upload_file` 從本機絕對路徑上傳

**各用戶端複製格式與放置位置**：

| 用戶端選項 | 複製內容格式 | 放置 / 使用方式 |
|---|---|---|
| `Claude Code` | 一條 `claude mcp add --transport http ayakaleaf … --header "Authorization: Bearer …"` 命令 | 在終端直接執行該命令（不是 JSON 檔案） |
| `ChatGPT Codex` | TOML 區段 `[mcp_servers.ayakaleaf]` | 附加到 `%USERPROFILE%\.codex\config.toml` |
| `ZCode` | 含 `features.mcp: true` 與 `mcp.servers` 的 JSON | 合併到 `%USERPROFILE%\.zcode\cli\config.json`（或專案根目錄 `zcode.json`） |
| `DevEco Code` | `{"mcp": {"ayakaleaf": …}}` | 合併到 `deveco.json` 的 `mcp` 節點 |
| `WorkBuddy` | `{"mcpServers": {"ayakaleaf": …}}` | 合併到 `%USERPROFILE%\.workbuddy\mcp.json` 的 `mcpServers` |
| `Antigravity` | `mcpServers` JSON | 合併到專案級 `.agent/mcp_config.json` |
| `通用 JSON` | `mcpServers` JSON | 任何支援 `mcpServers` 的 HTTP MCP 用戶端（Cursor 等） |

**工具與行為說明**：

- **服務管理工具**：`ayakaleaf_status`（狀態）、`ayakaleaf_deploy`（部署）、`ayakaleaf_start`（啟動）、`ayakaleaf_stop`（停止）、`ayakaleaf_logs`（查看日誌）。
- **專案與檔案工具**：`overleaf_context`、`overleaf_list_projects`、`overleaf_mcp_endpoint`、`overleaf_list_files`、`overleaf_read_file`，以及：
  - `overleaf_edit_file`（**局部修改推薦工具**）：一次可提交多條尋找替換補丁，全部匹配才寫入（全或無），寫後自動讀回校驗；若檔案已被協作者改動導致補丁失配，會明確提示重新讀取且本次不寫入任何變更
  - `overleaf_write_file`：整檔取代或新建，為「最後寫入者勝」語意；**拒絕覆蓋已存在的二進位檔案**，避免文字寫入損壞圖片
  - `overleaf_upload_file`：從本機絕對路徑上傳二進位檔案（圖片 / PDF 等）；**同名檔案已存在會被拒絕**——如需替換圖片，請先在工作台刪除舊檔案後重新上傳，或上傳到新路徑；文字類檔案（`.tex` / `.bib` / `.md` 等）請用 `overleaf_write_file` 走編輯器同通道
  - `overleaf_compile`：觸發編譯並回傳日誌尾部，可透過參數選擇同時回傳產生的 PDF 本機路徑
- 檔案讀寫與編譯全部經本機 MCP 單一連線完成，**無需 Git-Bridge、無需個人存取權杖、無需本機複製或 git 操作**。寫入與編輯器儲存同通道，工作台與線上協作者數秒內即時可見。不提供刪除工具（刪除 / 重新命名請在工作台操作）。如需 git 操作請在「設定 → Git 同步」中啟用 Git-Bridge；如需評論、專案設定等 Overleaf 原生功能，可另行連線 Overleaf 自帶的 MCP
- 存取權杖預設遮罩顯示（可點「顯示」查看），點「重新產生」可重設權杖——**重設後所有用戶端都需要重新複製設定**；MCP 服務隨啟動器執行，關閉啟動器即停止
- 所有端點僅本機可達（回環位址），權杖明文只應貼到你自己的用戶端設定，請勿分享或提交到版本庫
- ChatGPT 網頁端連接器要求公網 HTTPS，本機回環位址不適用（Codex CLI / IDE 可直接使用上方 TOML 設定）

</details>

<details>
<summary><strong>所有功能與設定</strong></summary>

### 工作台與編輯體驗

- **工作台與瀏覽器免登** —— 「打開工作台」（內嵌 WebView2）與「在瀏覽器中打開」均自動開戶並先驗證會話可存取專案列表，會話過期自動重新登入一次；瀏覽器經本機一次性權杖跳板注入 30 天 localhost 會話 Cookie 直達專案列表，全程免手動輸入帳號密碼
- **公式聯動** —— 左側選取 LaTeX 公式程式碼，右側 PDF 自動高亮對應位置並捲動定位（重用 Overleaf 內建 SyncTeX）
- **PDF 反向同步** —— 在 PDF 上點擊任意位置，編輯器自動跳到對應原始碼行並閃爍高亮（反向 SyncTeX 定位）；跨檔案定位失敗時自動回退官方雙擊流程
- **錯誤中文化** —— 編譯錯誤日誌附中文解釋（點錯誤跳原始碼行的官方互動保留）；Word / Markdown 匯入失敗同樣給出中文原因
- **符號面板拓展** —— 內建符號面板拓展為 LaTeX-Workshop 全量符號集：10 個中文分類、760+ 符號（在 Overleaf 原生符號之上合併增量），支援按名稱 / 關鍵字 / Unicode 搜尋，服務啟動時自動生效，無需手動操作
- **文件匯入（Pandoc）** —— 映像檔內建 Pandoc 3.x，在 Overleaf 容器內直接呼叫 pandoc 轉換（無需獨立沙箱容器），工作台直接匯入 Word / Markdown 文件；匯入失敗給出中文原因提示，超大文件自動攔截；「設定 → 文件與文獻」頁即時顯示 Pandoc 可用狀態與版本號（不可用時會提示更新執行環境映像檔）
- **瀏覽器預覽與下載** —— PDF 預覽支援分段載入。下載編譯後的 PDF 或專案 ZIP 時，瀏覽器會先檢查檔案內容，再儲存到本機。

### 範本、匯出與檔案同步

- **範本畫廊** —— 收錄 100 個範本條目（高校論文 / 通用學位論文 / 教學考試 / 競賽報告 / 期刊投稿），其中 63 套內建原始碼、3 套按需取得並快取，可離線預覽，支援下載 ZIP 或一鍵新建專案並自動設定編譯器；支援獨立畫廊視窗、工作台與瀏覽器頂欄「本地畫廊」入口及 `/ayaka-gallery/` 網頁畫廊；服務就緒後自動在背景匯入 5 個內建範本（略過同名項），無需手動開關或重試，詳見「範本畫廊」章節
- **可攜專案匯出** —— 在瀏覽器或工作台的專案列表 / 編輯器下載單個專案時，預設整理為可攜 ZIP：補全可唯一確認的原始碼與圖片副檔名、為不便跨平台的圖片路徑產生短檔名副本（保留原檔），並附 `AYAKA-BUILD.txt` 編譯說明；可隨時改下原始 ZIP，[查看匯出步驟](#project-export)
- **大檔案上傳** —— 服務端已設定 `MAX_UPLOAD_SIZE=10240`，nginx 與 Web 端上傳上限均為 10GB（覆蓋映像檔預設的 50MB 限制），可直接上傳大型專案 ZIP 與大體積附件
- **本地資料夾同步** —— 專案與本地資料夾雙向自動同步：本地編輯器儲存自動推送、工作台修改自動拉回；同一檔案雙端都改過時雙方版本均保留（衝突副本 + 明確提示），絕不靜默覆蓋

### 團隊協作與遠端組網

- **區域網路共享（團隊協作）** —— 服務頁「網路與協作」卡片即時顯示預設存取位址（隊友存取位址），同一區域網路的隊友用瀏覽器即可存取、註冊帳號並即時協同編輯；網路切換後位址自動重新整理，並自動排除 VPN / TUN 虛擬網卡（Mihomo / Clash 等），詳見「團隊協作」章節
- **遠端協作** —— 基於 EasyTier 的異地組網：「協作」頁將房主與隊友入口並排顯示，房主一鍵產生邀請碼開放本機 Overleaf 服務，異地隊友輸碼自動加入虛擬網路並轉發連接埠，自動開戶配對免註冊（完整啟動器零輸入登入，同一邀請碼重複加入沿用帳號），無需公網 IP 或連接埠映射，詳見「遠端協作」章節
- **輕量協作用戶端** —— AyakaCollabLite（≤ 50MB、免安裝、零額外執行環境依賴）分標準版與 Rust 版，均支援選擇協作語言、配對後自動登入直達專案列表、密碼預設隱藏與日誌隱去完整邀請碼；標準版為圓角介面，異地隊友無需完整啟動器即可加入協作，詳見「輕量協作用戶端」章節

### 服務部署與執行時管理

- **服務台** —— 右側「開始部署」一鍵部署內嵌執行時，左側「啟動 Ayakaleaf」/「停止服務」一鍵啟停並即時顯示啟動進度（狀態輪詢期間首次點擊也立即生效）；服務棧為 MongoDB 8.0 + Redis 7 + Overleaf（啟用 Git-Bridge 時另含 git-bridge 容器），自動初始化 MongoDB 副本集並探測就緒；仍有工作台、畫廊或同步視窗開啟時關閉主視窗改為隱藏而非結束，磁碟維護等操作進行中阻止結束
- **容器執行時** —— 基於 Windows WSL 3.0+ 內建容器能力（WSLC），**無需 Docker Desktop**，資料卷為獨立 vhd 檔案
- **首次啟動環境引導** —— 環境自檢頁列出 WSL / wslc / .NET 三項執行環境狀態，缺失項提供一鍵修復指引；啟動或部署偵測到環境未就緒時自動跳轉該頁
- **服務狀態頁** —— 容器執行狀態、資源占用、編譯工作、磁碟用量與最近日誌一頁可見，支援一鍵重新啟動服務與磁碟維護
- **映像檔變體** —— Overleaf 主映像檔按 TeX Live 年度版本區分：2026（預設，約 3.5GB，精選巨集套件集）、2025 約 3.3GB / 2024 約 3.2GB / 2023 約 3.2GB / 2022 約 3.0GB（供依賴舊版巨集套件行為的文件使用），另附「高中版」精簡映像檔（約 1.7GB，涵蓋高中九科與技術選考排版）
- **映像檔管理** —— 內建映像檔 tar.gz（`runtime/images`，多變體主映像檔 + 清單），部署時按所選變體自動載入並略過已安裝映像，重複載入冪等；頂部「映像」頁支援切換變體、查看目前映像、匯入 `.tar` / `.tar.gz` / `.tgz` 映像包、刪除映像，以及將「核對離線包」與「回收離線包」分開的兩步離線包管理
- **映像檔版本管理** —— 映像檔頁顯示目前使用映像檔與版本；匯入新版本映像檔包後重新啟動服務，自動以新映像檔重建容器（資料卷跨版本保留）；自訂映像覆蓋位於「設定 → 資源與磁碟 → 進階」
- **巨集套件管理**　啟動服務後，在「已安裝」中離線查詢容器內的套件，或切換到「可安裝」「全部套件」查詢線上套件庫。可依套件名稱、說明和檔名搜尋，例如輸入 `tikz.sty` 可找到 `pgf`。其他套件所依賴的項目無法單獨移除。新版會將透過面板補裝的套件名稱記錄在啟動器目錄的 `data/ayakaleaf/tex-packages.txt`，服務啟動後自動嘗試補裝缺少的項目，主動解除安裝會移除記錄。線上補裝需要與 TeX Live 年份相符的套件庫。

### 帳戶、安全與備份

- **本機使用者系統** —— 註冊 / 登入 / 多使用者切換（SQLite + PBKDF2），每使用者獨立資料目錄，啟動登入門禁
- **管理員與帳號聯動** —— 首個本機使用者自動開通伺服器端管理員；帳戶中心直達管理面板、一鍵重設 Ayakaleaf 密碼；刪除本機使用者時同步清理伺服器端帳號
- **伺服器端帳號管理** —— 服務頁「帳號管理」列出伺服器端全部帳號：搜尋 / 停用 / 恢復 / 重設密碼 / 授予或撤銷管理員；協作帳號帶「協作」標記並顯示隊友顯示名稱
- **帳號資料隔離** —— 帳號庫、憑證與使用者資料全部隨啟動器目錄存放，整個目錄複製即成可攜版，多個副本互不串號
- **本地 https 憑證匯出** —— 本地服務啟用 https 存取並自動產生僅限 localhost 的本機專屬葉憑證（非 CA，不能為其他網站簽發憑證，並自動清理舊版根 CA）加入目前使用者受信任根；「設定 → 註冊與安全」（左側「Ayakaleaf 功能」群組）的「本機 HTTPS 憑證」卡片可一鍵匯出憑證安裝包（同一張憑證 + 安裝 / 解除安裝腳本 zip），供本機其他瀏覽器、工具或帳戶安裝
- **備份還原** —— 資料卷即 vhd 檔案，頂部「備份」頁一鍵快照 / 還原
- **全量備份** —— 全部資料卷 + 帳號憑證 + 本機使用者庫 + 啟動器設定一鍵打包為單一 zip，一鍵還原

### 進階設定、個人化與更新

- **Pro 功能對齊（六頁設定）** —— 「設定」左側「Ayakaleaf 功能」群組拆為六個子頁：**文件與文獻**（Pandoc 文件匯入、Zotero / Mendeley 文獻引用，文獻服務並排顯示）、**AI 接入 (MCP)**（本機 MCP 服務與用戶端設定）、**Git 同步**（Git-Bridge 的 git 操作 + MCP Server、GitHub / GitLab / Gitea 雙向同步）、**註冊與安全**（註冊策略：開放 / 網域白名單 / 關閉、reCAPTCHA、洩露密碼檢查、本機 HTTPS 憑證匯出）、**品牌與語言**（站點名稱 / 導航標題 / 頁眉圖片、介面語言）、**資源與磁碟**（記憶體 / CPU 上限、磁碟維護、映像覆蓋與 SSO 等進階環境變數透傳）。Git 平台與 reCAPTCHA 等子選項按需展開，金鑰預設以密碼框隱藏、失焦儲存
- **多語言介面** —— 映像檔內建 18 種介面語言按需啟用（英語固定主連接埠，其餘語言依次 +1；啟用項在「設定 → 品牌與語言」設定）。編輯器內（工作台 WebView2 與外部瀏覽器均支援）可透過「檔案 → 設定 → 拼寫和語言」面板末尾新增的「介面語言」（介面顯示「界面语言」）下拉項切換（跳轉到目標語言連接埠同路徑，工作台內同步持久化偏好）；專案列表等非編輯器頁面可用頁尾語言選擇器
- **主題色** —— 天空藍、龍貓藍、當機藍、營火橘（Campfire 標誌色 #E2680C）四款內建主題色隨選隨切，淺色 / 深色模式均適配
- **本地版精簡與穩定性** —— 移除遙測、影片聯動背景、自訂首頁與 MC 遊戲目錄切換等本地服務用不到的功能；無法載入的損壞系統字型自動略過並寫入偵錯日誌，避免字型選擇報錯彈窗打斷操作；回報頁與錯誤報告均指向本倉庫 `Ayaka-Leaf-PCL` 的 Issues（不再拉取上游 PCL issues）
- **線上更新** —— 基於 GitHub Releases 的自動更新通道：啟動時按設定檢查新版本，下載後 SHA256 校驗並自動替換程式檔案，設定中可關閉；詳見「線上更新」章節

</details>

## 維護與開發

<details>
<summary><strong>線上更新與磁碟維護</strong></summary>

### 線上更新

自 2.1.0 起內建基於 GitHub Releases 的線上更新通道：

- **通道行為**：啟動時按「設定 → 軟體更新」（「設定」左側「啟動器」群組）「更新方式」下拉選單中選擇的模式檢查新版本（自動下載並安裝 / 自動下載並提示更新 / 僅提示有新版本 / 不自動檢查），下載完成後進行 SHA256 校驗，再自動替換程式檔案；也可在該頁點擊「檢查更新」手動觸發（該頁卡片與下拉選項標籤為介面固定文案）
- **總開關**：取消勾選「啟用更新通道」後，啟動器完全不檢查、不下載更新
- **下載加速**：優先經 ghfast.top / gh-proxy.com 加速下載，加速站點不可用時自動回退直連
- **獨立版本線**：版本號為本專案獨立維護，與上游 PCL2-CE 的版本號無關
- **存量版本**：2.0.0 及之前的版本未啟用更新通道，需手動下載一次新版 exe 替換，此後即可線上更新；已有帳號資料與設定不受升級影響

### 磁碟維護

在「服務 → 服務狀態 → 磁碟占用」（服務頁右側點擊「服務狀態」卡片進入）比較 Windows 上的 VHDX 檔案大小與 WSLC 檔案系統實際用量。差額包含中繼資料與對齊開銷，實際回收量以壓縮結果為準。離線套件另計。進入頁面或手動重新整理時才掃描目錄。

- 清理前請儲存專案。「停止並清理」會中斷編譯和協作，之後需手動啟動。工作階段的所有容器停止後，預設清理 24 小時未修改的編譯目錄與資源快取，以及 30 分鐘前的舊版輸出。保留各專案與使用者的最新輸出、原始碼、歷程、資料庫、憑證與記錄。
- 「設定 → 資源與磁碟 → 磁碟維護」（「設定」左側「Ayakaleaf 功能」群組下的「資源與磁碟」頁）可調整保留時間與提醒。停止後自動清理預設關閉，自動壓縮預設開啟。壓縮前會嘗試 TRIM，再以系統管理員權限呼叫 DiskPart。Overleaf 仍會自行清理快取。虛擬磁碟合計達到 20 GiB 或儲存磁碟剩餘不足 5 GiB 時提醒，設為 0 可關閉。
- **壓縮虛擬磁碟**會先嘗試 TRIM，再釋放 WSLC 工作階段並呼叫 Windows DiskPart，需要系統管理員授權；取消授權後，已釋放的卷內空間仍可重用。
- 遷移前請備份並關閉其他 WSLC 工具，停止全部容器後選擇另一個本機 NTFS 磁碟上的私人資料夾。啟動器會複製整個預設工作階段（含其他已停止的容器），核對 SHA256 與映像、容器、卷清單，並更新目前使用者的 [WSLC 儲存路徑](https://learn.microsoft.com/en-us/windows/wsl/wsl-container-settings)。確認專案與備份可用前請保留原件，新舊資料不會同步。
- **離線映像套件（核對與回收分開）**：在頂部「映像 → 離線映像包」點擊「核對離線包」只核對本機離線套件與已載入映像的完整 ID，**不會移動或刪除任何檔案**；匹配後才會列出檔案清單並顯示「回收離線包…」按鈕。點擊回收會彈出確認框，列出套件數量、總大小、檔案所在目錄與全部檔名，確認「移入回收站」後才執行（清空回收站後才釋放空間）。開發目錄的 `runtime` 可能透過聯結共用，彈窗會提醒目錄可能被多個啟動器共用，回收會影響所有共用副本。已載入的映像與執行中的服務不受影響；若之後映像遺失，「服務」頁會自動重新顯示「內嵌執行時映像缺失」卡片，補回離線套件後點「重新部署」即可從 `runtime\images` 補齊缺失映像（略過已載入的內建標籤，保留專案資料卷）。更新同名標籤請用同頁「匯入映像」（支援 `.tar` / `.tar.gz` / `.tgz`），再重新啟動服務重建容器。

</details>

<details>
<summary><strong>功能限制</strong></summary>

- **郵件不可用**：本機實例未設定 SMTP，確認郵件 / 密碼找回郵件無法傳送（註冊已自動略過電子郵件確認）；註冊策略選「網域白名單」時啟用郵件同樣無法送達，請知悉後再選用
- **OAuth 回呼可達性**：GitHub / GitLab / Gitea / Zotero / Mendeley 授權回呼要求存取者能存取網站位址；區域網路模式使用本機 IP，公網不可達時授權可能失敗
- **憑證安全**：AI 金鑰、OAuth Client Secret 等敏感設定儲存在本機加密設定來源中，容器重建指紋僅取 SHA256 雜湊，不寫日誌

</details>

<details>
<summary><strong>內嵌執行環境（runtime）</strong></summary>

`runtime\images\` 存放 WSLC 容器映像檔包，部署時由應用程式自動載入（冪等，重複載入無副作用），結構如下：

```
AyakaLauncher.exe
runtime\
└─ images\
   ├─ sharelatex-server-pro-tex2026.tar.gz # Overleaf 完整版映像檔（TeX Live 2026，約 3.5GB，內建 Pandoc 3.x + 精選完整巨集套件集）
   ├─ sharelatex-server-pro-hs.tar.gz    # Overleaf「高中版」精簡映像檔（約 1.7GB，高中九科 + 技術選考巨集套件保留集）
   ├─ sharelatex-server-pro-tex2025.tar.gz # Overleaf 完整版年度變體（TeX Live 2025，約 3.3GB）
   ├─ sharelatex-server-pro-tex2024.tar.gz # Overleaf 完整版年度變體（TeX Live 2024，約 3.2GB）
   ├─ sharelatex-server-pro-tex2023.tar.gz # Overleaf 完整版年度變體（TeX Live 2023，約 3.2GB）
   ├─ sharelatex-server-pro-tex2022.tar.gz # Overleaf 完整版年度變體（TeX Live 2022，約 3.0GB）
   ├─ git-bridge.tar.gz                  # Git-Bridge / MCP 服務映像檔（約 387MB，必選，Git 操作與三方同步依賴）
   ├─ mongo-8.0.tar.gz                   # MongoDB 8.0（約 300MB）
   ├─ redis-7.tar.gz                     # Redis 7（約 42MB）
   ├─ images-manifest.json               # 映像檔清單（變體、標籤、SHA256、建置時間）
   └─ *.sha256                           # 各映像檔包的 SHA256 校驗檔案
```

**多變體主映像檔**：Overleaf 主映像檔按 TeX Live 年度版本區分（2026 / 2025 / 2024 / 2023 / 2022），另附「高中版」精簡映像檔，部署時按所選變體載入對應映像檔包（未選中的變體包自動略過；磁碟緊張時可刪除不用的變體包）：

| 變體 | 映像檔包 | 體積 | 適用 |
|---|---|---|---|
| 完整版（TeX Live 2026，預設） | `sharelatex-server-pro-tex2026.tar.gz` | 約 3.5GB | 精選完整巨集套件集開箱即用，涵蓋中文支援與常見期刊 / 模板巨集套件 |
| 完整版（TeX Live 2025） | `sharelatex-server-pro-tex2025.tar.gz` | 約 3.3GB | 與完整版等價，TeX Live 固定為 2025；文件依賴舊版巨集套件行為時選用 |
| 完整版（TeX Live 2024） | `sharelatex-server-pro-tex2024.tar.gz` | 約 3.2GB | 與完整版等價，TeX Live 固定為 2024；文件依賴舊版巨集套件行為時選用 |
| 完整版（TeX Live 2023） | `sharelatex-server-pro-tex2023.tar.gz` | 約 3.2GB | 與完整版等價，TeX Live 固定為 2023；同上 |
| 完整版（TeX Live 2022） | `sharelatex-server-pro-tex2022.tar.gz` | 約 3.0GB | 與完整版等價，TeX Live 固定為 2022；同上 |
| 高中版（精簡） | `sharelatex-server-pro-hs.tar.gz` | 約 1.7GB | 面向高中九科（語數英 / 物化生 / 政史地）與技術選考（資訊技術 / 通用技術）排版裁剪；缺巨集套件時經服務頁「宏包管理」面板線上補裝 |

上述全部包合計約 12.4GB，**不入 git 倉庫**（`.gitignore` 已排除），Release 與網盤也都不再提供包含全部變體的單一整包。**網盤分發範圍**：5 個年度主映像在「按年份分的镜像」按年份提供，3 個基礎包與清單在「通用镜像」提供；**「高中版（精簡）」`hs` 包網盤暫未提供**，需自行建置或改選年度變體（詳見「快速開始 → 主下載源（網盤）」）。需要自行重建映像檔時，倉庫提供四種 TeX Live 層 Dockerfile：`tools/runtime/texlive-packages/Dockerfile`（精選集合，完整版預設）、`tools/runtime/texlive-full/Dockerfile`（scheme-full 全量）、`tools/runtime/texlive-hs/Dockerfile`（高中版精簡）、`tools/runtime/texlive-year/Dockerfile`（TeX Live 年度變體，`--build-arg TEXLIVE_YEAR` 指定年份），經 `tools/runtime/build-images.ps1` / `build-images.py` 一鍵建置（串聯 Pandoc 層 → TeX Live 層 → `wslc save` → SHA256 清單）。取得方式任選其一：

| 方式 | 適用映像檔 | 說明 |
|---|---|---|
| 網盤主下載源（按年份拆分） | 通用基礎包 + 5 個年度主映像 | 從「快速開始」下的「主下載源（網盤）」下載 `通用镜像` 全部檔案與所需年份目錄內的 `.tar.gz` / `.sha256`，全部平鋪進 exe 同級的 `runtime\images\` |
| `wslc` 自助匯出 | mongo / redis | 標準映像檔：`wslc pull mongo:8.0` 後 `wslc save -o runtime\images\mongo-8.0.tar.gz mongo:8.0`（redis 同理） |
| 本倉庫建置腳本 | sharelatex 多變體 / git-bridge / 高中版定製映像檔 | `pwsh tools\runtime\build-images.ps1`（預設精選集合；`-Variant hs` 精簡高中；`-Variant 2025` / `2024` / `2023` / `2022` 年度變體；`-Variant full` scheme-full） |

**放置位置**：從網盤下載後按要求**平鋪好**的 `runtime\`（或本地打包整合包裡的 `runtime\`），放在 exe 同級；原始碼開發放在**倉庫根目錄** `runtime\images\`（建置後自動 junction 掛到輸出目錄，見下節）。啟動器部署只掃描 `runtime\images\` 頂層的 `*.tar*` 檔案。

</details>

<a id="development"></a>

<details>
<summary><strong>本機開發</strong></summary>

### 前置要求

| 相依套件 | 版本 | 安裝方式 |
|---|---|---|
| .NET SDK | 10 | [get.dot.net/10](https://get.dot.net/10) |
| WSL | 3.0+ | 系統管理員 PowerShell：`wsl --install --no-distribution`，再 `wsl --update` |
| 容器執行環境 | WSLC | 隨 WSL 3.0+ 內建，**無需 Docker Desktop** |

### 建置步驟

```powershell
# 1. 複製倉庫
git clone https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL.git
cd Ayaka-Leaf-PCL

# 2. 擺放 runtime：把上節取得的 4 個基礎映像檔包放到倉庫根目錄
#    runtime\images\sharelatex-server-pro-tex2026.tar.gz
#    runtime\images\git-bridge.tar.gz
#    runtime\images\mongo-8.0.tar.gz
#    runtime\images\redis-7.tar.gz
#    （可選變體包：sharelatex-server-pro-hs.tar.gz / sharelatex-server-pro-tex2025.tar.gz / sharelatex-server-pro-tex2024.tar.gz / sharelatex-server-pro-tex2023.tar.gz / sharelatex-server-pro-tex2022.tar.gz）

# 3. 建置並執行
dotnet run --project "Plain Craft Launcher 2"
```

> 💡 **從網盤準備開發用 `runtime`**：上面程式碼區塊要求的 4 個映像包直接從網盤下載即可，不用打整包——3 個基礎包（`git-bridge` / `mongo-8.0` / `redis-7`，連 `.sha256` 一起）在 `runtimes/通用镜像/`，`sharelatex-server-pro-tex2026.tar.gz`（連 `.sha256`）與 `images-manifest.json` 分別在 `runtimes/按年份分的镜像/TeXLive2026/` 與 `通用镜像/`，下載後放入**倉庫根目錄 `runtime\images\`** 平鋪即可。可選其它年份包同樣從對應 `TeXLive<年份>` 目錄下載平鋪（高中版 `hs` 包網盤未提供，需自行建置）。

也可以用 Visual Studio / Rider / VS Code 開啟方案（`Plain Craft Launcher 2.slnx`）直接 F5。

**runtime junction 機制**：倉庫根目錄的 `runtime\` 是映像檔包的真實存放處；每次建置後，csproj 中的 `LinkAyakaleafRuntime` Target 會把輸出目錄 `bin\<設定>\net10.0-windows\runtime` 以目錄聯結（junction）指向它，`dotnet publish` 輸出目錄由 `LinkAyakaleafRuntimeOnPublish` 同樣處理——避免每次建置複製約 12.4GB，應用程式執行時從 exe 旁的 `runtime\images` 讀取。對倉庫根目錄 `runtime\` 的修改在下次執行時即時生效。注意：在「映像」頁回收共用目錄的離線包，會影響所有指向同一 `runtime\` 的副本。

**首次執行流程**：註冊本機使用者並登入 → 「服務」頁右側「部署內嵌執行環境」卡片點擊「**開始部署**」（自動載入映像檔、初始化 MongoDB 複本集）→ 左側點擊「**啟動 Ayakaleaf**」→ 就緒後點擊「**打開工作台**」或「**在瀏覽器中打開**」。可用 `wslc images` 確認映像檔、`wslc list` 確認容器（mongo / redis / overleaf；啟用 Git-Bridge 時另見 git-bridge 容器）均已就緒。

</details>

<details>
<summary><strong>發佈與分發（Release）</strong></summary>

主程式統一從 [GitHub Releases](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases) 下載，執行環境映像從「快速開始」下的「主下載源（網盤）」按「通用映像 + 年份主映像」分別取得；**Release 僅附帶主程式與輕量協作用戶端，不再附帶執行環境包**。附件如下（輕量端獨立編號，版本號與主程式不同）：

| 附件 | 說明 |
|---|---|
| `AyakaLauncher_Release_x64.exe`（+ `.sha256`） | x64 主程式，Framework-dependent 單一檔案，需 [.NET 10 Desktop Runtime](https://get.dot.net/10) |
| `AyakaLauncher_Release_arm64.exe`（+ `.sha256`） | ARM64 主程式（檔名中為小寫 `arm64`），需求同上 |
| `AyakaCollabLite_<版本>_x64.zip` / `AyakaCollabLite_<版本>_arm64.zip`（+ `.sha256`） | 標準版輕量協作用戶端（≤ 50MB），完整解壓縮後執行 `CollabLite.bat` |
| `AyakaCollabLite-Rust_<版本>_x64.zip` / `AyakaCollabLite-Rust_<版本>_arm64.zip`（+ `.sha256`） | Rust 版輕量協作用戶端（≤ 50MB），完整解壓縮後執行 `collab-lite.exe` |

> ℹ️ **發佈管道差異**：推送 `v*` 標籤觸發的 CI（`.github/workflows/release.yml`）自動上傳主程式（x64 / arm64）與 **Rust 版**輕量端（x64 / arm64）；**標準版**輕量端由 `python release.py --upload ... --with-collab-lite` 一併上傳，或由維護者手動補充到同一 Release。下載時以 Release 頁實際列出的檔案為準。

> 輕量端自 v2.2.9 起獨立編號。需要本次協作改進時，請下載 v2.2.12 發佈頁面中的安裝包。

> 📌 **執行環境說明**：網盤執行環境在 `runtimes/` 下分為「通用镜像」（`git-bridge` / `mongo-8.0` / `redis-7` 與清單）和「按年份分的镜像」（`TeXLive2022`–`TeXLive2026` 五個年份子目錄），均為 `.tar.gz` 散裝包附 `.sha256`，按需下載後平鋪進 `runtime\images\`。年度主映像均內建 Pandoc 3.x 與中文支援；**網盤暫未提供高中版精簡包**（高中版映像需自行建置，其缺巨集套件可經服務頁「宏包管理」面板線上補裝）。

### 部署步驟

1. 從 [GitHub Releases](https://github.com/BluesilveEmperor/Ayaka-Leaf-PCL/releases) 下載 `AyakaLauncher_Release_<平台>.exe`（`<平台>` 為 `x64` 或 `arm64`），放到一個乾淨目錄
2. 按「快速開始 → 主下載源（網盤）」下載 `通用镜像` 全部 7 個檔案與所選年份目錄的 `.tar.gz` + `.sha256`，在 exe 同級建 `runtime\images\` 並**全部平鋪**放入（至少包含 `git-bridge.tar.gz`、`mongo-8.0.tar.gz`、`redis-7.tar.gz` 與所選年份 `sharelatex-server-pro-tex20XX.tar.gz` 四個映像檔包）
3. 若下載的不是 2026 年份，先在啟動器「映像」頁把變體切到對應年份；執行 exe，按「快速開始」完成首次部署

### 執行環境包的分發方式

執行環境映像檔不進入倉庫，乾淨的 CI 建置機器無法憑空產生執行環境包。因此 **Release 不附帶執行環境，對外統一由網盤「通用镜像 + 按年份拆分的主映像」散裝分發**（不再使用網盤整包 `runtime.7z`）。本機執行 `pwsh release.ps1` / `python release.py` 仍會在 `release\` 下產生 `runtime.zip`（加 `-WithBundle` 時產生整合包），供本機整合與離線分發使用，但不會上傳到 Release。

### 為何 runtime 不進入程式碼倉庫

單一主映像包約 3.0–3.6GB（sharelatex-server-pro 完整版），遠超 GitHub 一般倉庫 100MB 的單檔上限，因此執行環境映像不打入 git，也不隨 Release 附件分發，改由網盤按通用基礎包與 TeX Live 年份拆分提供。倉庫內的 `runtime\` 目錄僅供本機開發使用，已在 `.gitignore` 中忽略。

### 本機打包

本地打包腳本有 PowerShell 與 Python 兩個等價實作（`release.ps1` / `release.py`），任選其一：

```powershell
# PowerShell 版：x64 與 arm64 分別建置（-Platform 省略時預設 auto 自動探測本機架構）
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform x64
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform arm64
```

```bash
# Python 版（需要 Python 3.9+，僅標準庫）：x64 與 arm64
python release.py --configuration Release --platform x64
python release.py --configuration Release --platform arm64
```

```powershell
# 可選：同時產出整合包（Python 版把 -WithBundle 換成 --with-bundle）
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform x64 -WithBundle
pwsh -ExecutionPolicy Bypass -File release.ps1 -Configuration Release -Platform arm64 -WithBundle

# 可選：用 -Images 精選 Overleaf 變體（Python 版用 --images），減小包體
# 合法值：2026 / hs / 2025 / 2024 / 2023 / 2022 逗號組合，或 all（預設）
# 注意：4 個基礎映像（含 2026 完整版）無論白名單為何都必須預先齊備
pwsh -ExecutionPolicy Bypass -File release.ps1 -Platform x64 -Images 2026,hs

# 可選：隨發佈一併建置輕量協作用戶端（兩個版本各有獨立開關）
# Python 版分別對應 --with-collab-lite 與 --with-rust-collab-lite（首次建置需連網下載 EasyTier 並校驗雜湊）
pwsh -ExecutionPolicy Bypass -File release.ps1 -Platform x64 -WithCollabLite -WithRustCollabLite
```

> `runtime.zip` 與平台無關，ARM64 重跑僅重新打包覆蓋、內容不變；Release 與網盤均不再分發這份 `runtime.zip`（網盤直接分發拆分的 `.tar.gz` 映像包），它僅供本機整合包與離線分發使用。

打包前腳本依序執行以下校驗：
1. 專案根必須存在 `runtime\` 目錄：不存在則腳本報錯結束，提示先準備執行環境映像再放入
2. `runtime\images\` 下四個必備映像——`sharelatex-server-pro-tex2026.tar.gz`、`git-bridge.tar.gz`、`mongo-8.0.tar.gz`、`redis-7.tar.gz`——必須全部存在（即使使用 `-Images` 精選其他變體，這四個也不會豁免）。按目前網盤結構，前 3 個基礎包來自 `通用镜像`，2026 主映像來自 `按年份分的镜像/TeXLive2026`，本地打包前**至少**要把這兩個目錄的檔案下載並平鋪到專案根 `runtime\images\`；`-Images` 另選的年份變體也須先把對應 `TeXLive<年份>` 目錄的包下載平鋪（高中版 `hs` 包網盤未提供，選 `hs` 前須先用建置腳本自行產生 `sharelatex-server-pro-hs.tar.gz`）

| 產物 | 產生條件 | 說明 |
|---|---|---|
| `release\AyakaLauncher_<設定>_<平台>.exe` | 預設 | 本地建置的主程式（`<平台>` 為 `x64` / `arm64`）；`--upload` 或 CI 上傳時會以 `AyakaLauncher_Release_<平台>.exe` 命名 |
| `release\runtime.zip` | 預設 | 內嵌執行環境映像檔包（受 `-Images` 白名單影響），全量約 12.4GB，僅供本機整合包使用，不再隨 Release 分發 |
| `release\AyakaLauncher_<版本>_<設定>_<平台>.zip` | 加 `-WithBundle` / `--with-bundle` | exe + runtime 整合包（受 `-Images` 白名單影響），全量約 12.4GB，適合離線分發 |
| `release\AyakaCollabLite_<版本>_<平台>.zip`（+ `.sha256`） | 預設校驗已有產物 / `-WithCollabLite`（`--with-collab-lite`）時先建置 | 標準版輕量協作用戶端安裝包（≤ 50MB） |
| `release\AyakaCollabLite-Rust_<版本>_<平台>.zip`（+ `.sha256`） | 預設校驗已有產物 / `-WithRustCollabLite`（`--with-rust-collab-lite`）時先建置 | Rust 版輕量協作用戶端安裝包（≤ 50MB） |
| `dist\AyakaLauncher.exe` | `dist\` 存在時自動同步 | 本機日常執行目錄（runtime 以 junction 掛載）隨發佈重新整理；啟動器正在執行時僅警告跳過 |

**上傳 GitHub Release（Python 版）**：`release.py` 額外支援 `--upload` 模式（需已登入的 [GitHub CLI `gh`](https://cli.github.com/)，未偵測到 `gh` 時改為印出完整手動上傳清單），按 `--platform`（支援逗號分隔如 `x64,arm64`）逐平台建置主程式並附上 SHA256 檔案及已有 / 指定建置的輕量端包（`--upload` 不上傳 `runtime.zip` 或整合包）：

```powershell
python release.py --upload --platform x64,arm64 --tag v2.2.12 --notes-file .github/release-notes/v2.2.12.md --with-collab-lite --with-rust-collab-lite
```

打包僅用各語言標準庫（PowerShell 的 `System.IO.Compression` / Python 的 `zipfile`），無第三方依賴。本機日常執行無需打包——`dist\` 與建置輸出目錄的 runtime 均已透過 junction 掛好。

</details>

## 授權與致謝

- `Plain Craft Launcher 2/` 使用[上游自訂授權條款](Plain%20Craft%20Launcher%202/LICENCE)
- 其餘目錄使用 [Apache License 2.0](LICENSE)

<details>
<summary><strong>致謝</strong></summary>

- [PCL Community Edition](https://github.com/PCL-Community/PCL-CE) —— UI 框架與工程基礎
- [Meloong-Git/PCL](https://github.com/Meloong-Git/PCL) —— 上游原始專案
- [Overleaf](https://github.com/overleaf/overleaf) —— 內建的協作 LaTeX 服務
- [Ayakaleaf](https://github.com/ayaka-notes/ayakaleaf-pro) —— 上游 Overleaf 客製化伺服端，本專案內嵌執行環境與工作台的伺服端來源
- [Campfire](https://github.com/Xocio/Campfire) —— 異地 / 異網協作方案與「營火橘」主題色的設計參考
- [LaTeX-Workshop](https://github.com/James-Yu/LaTeX-Workshop) —— 符號面板拓展所採納的全量符號集來源

</details>
