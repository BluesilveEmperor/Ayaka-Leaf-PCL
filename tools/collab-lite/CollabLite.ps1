# ============================================================================
#  Ayaka 协作轻量端（CollabLite）
# ----------------------------------------------------------------------------
#  给未安装 AyakaLauncher 的队友使用的最小协作客户端：
#  输入房主邀请码（A/XXXX-XXXX-XXXX-XXXX）→ 加入 EasyTier 虚拟网络 →
#  寻找房主 → 建立本地端口转发 → 浏览器访问 http://localhost:<端口> 协同编辑。
#
#  实现与主程序 PCL.Core\Ayakaleaf\Collab\ 保持同一契约（加入流程逐行对齐
#  CollabSession.JoinAsync / EasyTierConfig.ToToml / CollabCode）：
#   - 邀请码：16 位 base31 + 位置加权模 31 校验（字母表去除 0/1/I/O/L）
#   - 网络：network_name = ayaka-collab-<前 8 位>，network_secret = <后 8 位>
#   - 发现协议：房主 hostname 编码端口结构 ayaka-host-<主端口>-<语言数>，
#     队友 hostname 携带协作账号标识，与完整端、Rust 端一致
#   - 转发：本地沿用房主同端口号，被占用时改用空闲端口
#   - 内置 EasyTier v2.6.4 官方二进制（与主程序同版本，协议兼容）
#
#  自动配对（受邀端免注册自动开户 + 登录）与主程序同一契约，逐行对齐位置：
#   - 显示名清洗 ConvertTo-SanitizedName
#     ← CollabGuestAccountStore.SanitizeDisplayName
#     （去空白 → 小写 → 仅保留 [a-z0-9._-] 其余替换 _ → 空回退 guest → 截断 32 字符）
#   - 协作邮箱 {清洗名}.{4 位十六进制实例标识}@collab.ayaka.local
#     ← CollabGuestAccountStore.BuildCollabEmail；
#     实例标识持久存解压目录 guest-id.txt（一次生成只读）
#     ← CollabGuestAccountStore.GetOrCreateGuestId
#   - 随机密码 New-CollabPassword（24 字符，排除易混字符同一字符集）
#     ← CollabGuestAccountStore.GenerateCollabPassword
#   - 凭据 Read/Write-CollabCredential（Email 明文 + DPAPI（CurrentUser）密文，
#     临时文件 + 原子替换，存解压目录 collab-accounts\{16 位邀请码}.json）
#     ← CollabGuestAccountStore.TryLoadCredential / SaveCredential；
#     同码既有凭据直接登录不开户，损坏凭据按无凭据重新开户
#   - 注册/登录 Invoke-CollabPost（/register /login 表单 _csrf/email/password、
#     CSRF 解析 ol-csrfToken、预热重试 5 次 × 2 秒、只认本次 Set-Cookie 的
#     overleaf.sid、「已存在」→冲突建议、「停用」→停用文案）
#     ← CollabAccountClient.RegisterAsync / LoginAsync
#   - Pair 失败不回滚转发（对齐主程序 D4：配对是转发就绪后的独立子状态，可重试）
#
#  运行要求：Windows 10 1607+ / 64 位，系统自带 PowerShell 5.1，无需任何安装。
#
#  状态机（UI 定时器驱动，每步只做一次快速阻塞调用，避免长阻塞卡死界面）：
#   Idle → WaitCore → FindHost → Forward → Probe → Pair → Ready / Error
# ============================================================================
#requires -Version 5.1

$ErrorActionPreference = 'Stop'

# DPAPI（ProtectedData，CurrentUser）—— 协作凭据加密，与主程序同一保护方式
Add-Type -AssemblyName System.Security

# 浏览器单次登录。只监听本机，由随机路径换取会话。重试、断开或退出时立即撤销。
Add-Type -TypeDefinition @"
using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
public sealed class AyakaBrowserGrant : IDisposable {
    readonly TcpListener server = new TcpListener(IPAddress.Loopback, 0);
    readonly string host, path, response;
    readonly DateTime expiry = DateTime.UtcNow.AddSeconds(30);
    volatile bool cancelled;
    public string Url { get { return "http://" + host + path; } }
    public AyakaBrowserGrant(int port, string sid) {
        if (port < 1 || port > 65535 || String.IsNullOrWhiteSpace(sid)) throw new ArgumentException();
        foreach (char c in sid) if (c < 33 || c > 126 || ";,\"\\\\".IndexOf(c) >= 0) throw new ArgumentException();
        byte[] token = new byte[24];
        using (var rng = RandomNumberGenerator.Create()) rng.GetBytes(token);
        path = "/open/" + BitConverter.ToString(token).Replace("-", "");
        response = "HTTP/1.1 302 Found\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\n" +
            "Set-Cookie: overleaf.sid=" + sid + "; Path=/; HttpOnly; SameSite=Lax\r\n" +
            "Location: http://127.0.0.1:" + port + "/project\r\nConnection: close\r\nContent-Length: 0\r\n\r\n";
        server.Start();
        host = server.LocalEndpoint.ToString();
        ThreadPool.QueueUserWorkItem(Serve);
    }
    void Serve(object state) {
        try {
            while (!cancelled && DateTime.UtcNow < expiry) {
                if (!server.Pending()) { Thread.Sleep(30); continue; }
                using (TcpClient client = server.AcceptTcpClient()) {
                    client.ReceiveTimeout = client.SendTimeout = 600;
                    try {
                        using (NetworkStream stream = client.GetStream()) {
                            var data = new byte[8192];
                            int len = 0;
                            DateTime until = DateTime.UtcNow.AddSeconds(1);
                            while (len < data.Length && !cancelled && DateTime.UtcNow < until) {
                                int n = stream.Read(data, len, data.Length - len);
                                if (n == 0) break;
                                len += n;
                                string text = Encoding.ASCII.GetString(data, 0, len);
                                int end = text.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                                if (end < 0) continue;
                                if (!text.StartsWith("GET " + path + " HTTP/1.1\r\n", StringComparison.Ordinal) ||
                                    text.Substring(0, end + 2).IndexOf("\r\nHost: " + host + "\r\n", StringComparison.OrdinalIgnoreCase) < 0 ||
                                    cancelled || DateTime.UtcNow >= expiry) break;
                                var bytes = Encoding.ASCII.GetBytes(response);
                                stream.Write(bytes, 0, bytes.Length);
                                return;
                            }
                        }
                    } catch (IOException) { }
                }
            }
        } catch (SocketException) { } catch (ObjectDisposedException) { }
          catch (InvalidOperationException) { }
        finally { Dispose(); }
    }
    public void Dispose() {
        lock (server) { if (!cancelled) { cancelled = true; server.Stop(); } }
    }
}
"@

function Clear-BrowserGrant {
    if ($script:BrowserGrant) { $script:BrowserGrant.Dispose(); $script:BrowserGrant = $null }
}

# ---- 常量 ----
$script:Version = '1.4.0'
$script:BaseDir = $PSScriptRoot
$script:CoreExe = Join-Path $script:BaseDir 'easytier\easytier-core.exe'
$script:CliExe = Join-Path $script:BaseDir 'easytier\easytier-cli.exe'

# 邀请码字母表（与主程序 CollabCode 一致：去除 0/1/I/O/L 防混淆）
$script:Alphabet = '23456789ABCDEFGHJKMNPQRSTUVWXYZ'
$script:HostPrefix = 'ayaka-host-'
$script:GuestPrefix = 'ayaka-guest-'

# 自动配对契约常量（与主程序 CollabGuestAccountStore 逐行对齐）
$script:CollabDomain = 'collab.ayaka.local'      # 协作账号邮箱域名（CollabEmailDomain）
$script:PasswordChars = 'ABCDEFGHJKLMNPQRSTUVWXYZabcdefghijkmnpqrstuvwxyz23456789' # GenerateCollabPassword 字符集
$script:GuestIdFile = Join-Path $script:BaseDir 'guest-id.txt'     # 实例标识（一次生成只读）
$script:CollabAccountsDir = Join-Path $script:BaseDir 'collab-accounts' # 凭据目录（按邀请码隔离）

# 内置公共节点（与主程序 CollabNodes.BuiltIn 一致）
$script:BuiltInNodes = @(
    'tcp://225284.xyz:11010'
    'tcp://easytier.weiai.org.cn:11010'
    'udp://et.basd1.de:11010'
    'wss://et.chinokou.cn'
    'https://et-public.lctn.top'
)

# ---- 运行状态（全部挂在 $script: 上，事件处理器跨作用域可见） ----
$script:State = 'Idle'            # Idle / WaitCore / FindHost / Forward / Probe / Pair / Ready / Error
$script:CoreProcess = $null
$script:RpcPort = 0
$script:ConfigPath = ''
$script:InviteDigits = ''         # 16 位数字串（大写无分隔符）
$script:HostInfo = $null          # 房主成员（hostname/IPv4/latency/direct）
$script:MainPort = 0              # 房主主端口
$script:PortCount = 0             # 房主语言端口数
$script:Forwards = @()            # 已建立的转发：@{ Local=..; Remote=.. }
$script:Languages = @()           # 探测到的语言：@{ Name=..; LocalPort=.. }
$script:FindAttempts = 0
$script:ForwardIndex = 0
$script:ForwardRetry = 0
$script:ProbeIndex = 0
$script:Tick = 0
$script:HostMissCount = 0

# ---- 自动配对状态（Pair 阶段子状态机，对齐主程序 CollabSession.RunPairingAsync） ----
$script:PairStage = ''            # '' / Prepare / Csrf / Register / Login
$script:PairWaitTicks = 0         # CSRF 预热重试退避（500ms × 4 = 2 秒）
$script:CsrfAttempts = 0
$script:CsrfToken = ''
$script:CollabEmail = ''
$script:CollabPassword = ''       # 仅存在于内存与界面展示，绝不写日志/文件（FR-003）
$script:NeedRegister = $false
$script:PairError = ''
$script:WebSession = $null        # 配对专用 Web 会话（CSRF + 注册/登录共用，与浏览器无关）

# ============================================================
#  工具函数
# ============================================================

function Write-Log {
    param([string]$Text)
    $line = ('[{0:HH:mm:ss}] {1}' -f [datetime]::Now, $Text)
    if ($script:TxtLog) {
        $script:TxtLog.AppendText($line + [Environment]::NewLine)
        # 控制台同步输出（ bat 直接 -File 运行时通常无控制台，忽略报错）
        try { Write-Host $line } catch { }
    }
}

function Get-RandomHex {
    param([int]$Digits)
    $bytes = New-Object byte[] (($Digits + 1) / 2)
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    return ([BitConverter]::ToString($bytes) -replace '-', '').ToLowerInvariant().Substring(0, $Digits)
}

function Test-LocalPortFree {
    param([int]$Port)
    $listener = $null
    try {
        $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, $Port)
        $listener.Start()
        return $true
    } catch [System.Net.Sockets.SocketException] {
        return $false
    } finally {
        if ($listener) { $listener.Stop() }
    }
}

function Get-FreePort {
    $listener = New-Object System.Net.Sockets.TcpListener([System.Net.IPAddress]::Loopback, 0)
    try {
        $listener.Start()
        return ($listener.LocalEndpoint -as [System.Net.IPEndPoint]).Port
    } finally {
        $listener.Stop()
    }
}

# ============================================================
#  自动配对（契约逐行对齐 PCL.Core\Ayakaleaf\Collab\，对齐位置见文件头注释）
# ============================================================

# 显示名清洗 ← CollabGuestAccountStore.SanitizeDisplayName：
# 去首尾空白 → 转小写 → 仅保留 [a-z0-9._-] 其余替换 _ → 空回退 guest → 截断 32 字符（MaxDisplayNameLength）
function ConvertTo-SanitizedName {
    param([string]$DisplayName)
    $lower = ''
    if ($DisplayName) { $lower = $DisplayName.Trim().ToLowerInvariant() }
    $sb = New-Object System.Text.StringBuilder
    foreach ($c in $lower.ToCharArray()) {
        if ("$c" -cmatch '^[a-z0-9._-]$') { [void]$sb.Append($c) } else { [void]$sb.Append('_') }
    }
    $name = $sb.ToString()
    if ($name.Length -eq 0) { return 'guest' }
    if ($name.Length -gt 32) { return $name.Substring(0, 32) }
    return $name
}

# 实例标识 ← CollabGuestAccountStore.GetOrCreateGuestId：
# 4 位小写十六进制，一次生成持久只读（重复加入身份稳定的基石）
function Get-OrCreateGuestId {
    if (Test-Path -LiteralPath $script:GuestIdFile) {
        try {
            $value = ([System.IO.File]::ReadAllText($script:GuestIdFile)).Trim()
            if ($value -cmatch '^[0-9a-f]{4}$') { return $value }
        } catch { }
    }
    $guestId = Get-RandomHex 4
    $tempFile = $script:GuestIdFile + '.tmp'
    try {
        [System.IO.File]::WriteAllText($tempFile, $guestId, (New-Object System.Text.UTF8Encoding($false)))
        [System.IO.File]::Move($tempFile, $script:GuestIdFile)
    } catch {
        # 写入失败（如另一进程已并发生成）：重读文件保留先写进程的标识；临时文件尽力清理
        try { if (Test-Path -LiteralPath $tempFile) { Remove-Item -LiteralPath $tempFile -Force } } catch { }
        try {
            $value = ([System.IO.File]::ReadAllText($script:GuestIdFile)).Trim()
            if ($value -cmatch '^[0-9a-f]{4}$') { return $value }
        } catch { }
    }
    Write-Log ('已生成协作实例标识（guest-id），本实例协作账号后缀固定为 .' + $guestId)
    return $guestId
}

# 随机密码 ← CollabGuestAccountStore.GenerateCollabPassword：24 字符，排除易混字符同一字符集
function New-CollabPassword {
    $bytes = New-Object byte[] 24
    $rng = [System.Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $sb = New-Object System.Text.StringBuilder 24
    foreach ($b in $bytes) { [void]$sb.Append($script:PasswordChars[$b % $script:PasswordChars.Length]) }
    return $sb.ToString()
}

# 凭据文件路径（按 16 位邀请码隔离 ← NormalizeInviteKey 语义；InviteDigits 已是 16 位数字串）
function Get-CredentialPath {
    return (Join-Path $script:CollabAccountsDir ($script:InviteDigits + '.json'))
}

# 读取既有协作凭据 ← CollabGuestAccountStore.TryLoadCredential：
# 不存在/文件损坏/JSON 非法/DPAPI 解密失败统一返回 $null，按「无凭据」走重新开户路径
function Read-CollabCredential {
    param([string]$Path = (Get-CredentialPath))
    try {
        if (-not (Test-Path -LiteralPath $path)) { return $null }
        $saved = ([System.IO.File]::ReadAllText($path)) | ConvertFrom-Json
        $email = "$($saved.Email)"
        $encrypted = "$($saved.Password)"
        if (-not $email -or -not $encrypted) { return $null }
        $plain = [System.Text.Encoding]::UTF8.GetString([System.Security.Cryptography.ProtectedData]::Unprotect(
                [Convert]::FromBase64String($encrypted), $null,
                [System.Security.Cryptography.DataProtectionScope]::CurrentUser))
        if (-not $plain) { return $null }
        return @{ Email = $email; Password = $plain }
    } catch {
        return $null
    }
}

function Select-PreviousCredential {
    param([string]$Email, [string]$ExcludedPassword)
    if (-not $Email.EndsWith('@collab.ayaka.local')) { return $null }
    $seen = New-Object 'System.Collections.Generic.HashSet[string]'
    $files = Get-ChildItem -LiteralPath $script:CollabAccountsDir -File -Filter '*.json' -ErrorAction SilentlyContinue |
        Sort-Object LastWriteTimeUtc -Descending
    foreach ($file in $files) {
        if ($file.BaseName.Length -ne 16 -or -not (Find-InviteCode $file.BaseName)) { continue }
        $saved = Read-CollabCredential -Path $file.FullName
        if (-not $saved -or $saved.Email -ne $Email -or $saved.Password -ceq $ExcludedPassword -or
            -not $seen.Add($saved.Password)) { continue }
        $prefix = $file.BaseName.Substring(0,4)
        $message = "本机曾用 $Email 加入 A/$prefix-… 。`n`n是同一房主换了邀请码吗？选「是」将使用原密码登录并保留项目权限。不同房主请选择「否」，以免向对方发送原密码。"
        if ([System.Windows.Forms.MessageBox]::Show($form, $message, '确认协作房主', 'YesNo', 'Question', 'Button2') -eq 'Yes') {
            return $saved
        }
    }
    return $null
}

# 原子写入协作凭据 ← CollabGuestAccountStore.SaveCredential：
# Email 明文 + DPAPI（CurrentUser）Base64 密文（绝不明文落盘），临时文件 + 原子替换
function Write-CollabCredential {
    param([string]$Email, [string]$Password)
    $path = Get-CredentialPath
    if (-not (Test-Path -LiteralPath $script:CollabAccountsDir)) {
        New-Item -ItemType Directory -Path $script:CollabAccountsDir -Force | Out-Null
    }
    $encrypted = [Convert]::ToBase64String([System.Security.Cryptography.ProtectedData]::Protect(
            [System.Text.Encoding]::UTF8.GetBytes($Password), $null,
            [System.Security.Cryptography.DataProtectionScope]::CurrentUser))
    $json = ConvertTo-Json ([ordered]@{ Email = $Email; Password = $encrypted }) -Compress
    $tempFile = $path + '.tmp'
    try {
        [System.IO.File]::WriteAllText($tempFile, $json, (New-Object System.Text.UTF8Encoding($false)))
        Move-Item -LiteralPath $tempFile -Destination $path -Force
    } catch {
        try { if (Test-Path -LiteralPath $tempFile) { Remove-Item -LiteralPath $tempFile -Force } } catch { }
        throw
    }
}

# 表单编码（PS 5.1 的 IWR 不支持 Hashtable 直转表单，手工编码，语义同 FormUrlEncodedContent）
function ConvertTo-FormBody {
    param([hashtable]$Fields)
    $sb = New-Object System.Text.StringBuilder
    foreach ($key in @($Fields.Keys)) {
        if ($sb.Length -gt 0) { [void]$sb.Append('&') }
        [void]$sb.Append([System.Uri]::EscapeDataString("$key"))
        [void]$sb.Append('=')
        [void]$sb.Append([System.Uri]::EscapeDataString("$($Fields[$key])"))
    }
    return $sb.ToString()
}

# 汇总响应的全部 Set-Cookie 头（PS 5.1 / 7 均兼容，多段以逗号连接）
function Get-SetCookieHeader {
    param($Response)
    if (-not $Response -or -not $Response.Headers) { return '' }
    $header = $null
    try { $header = $Response.Headers['Set-Cookie'] } catch { }
    if (-not $header) { return '' }
    return ((@($header)) -join ', ')
}

# 判断本次响应是否下发非空 overleaf.sid
# ← CollabAccountClient._ResponseSetsSessionCookie + _ReadCookie（只认本次响应，禁止复用陈旧会话）
function Test-ResponseSetsSid {
    param([string]$SetCookieHeader)
    if (-not $SetCookieHeader) { return $false }
    foreach ($segment in ($SetCookieHeader -split ',')) {
        $trim = $segment.TrimStart()
        if ($trim.StartsWith('overleaf.sid=', [System.StringComparison]::OrdinalIgnoreCase)) {
            $value = $trim.Substring('overleaf.sid='.Length)
            $semi = $value.IndexOf(';')
            if ($semi -ge 0) { $value = $value.Substring(0, $semi) }
            if ($value.Trim().Length -gt 0) { return $true }
        }
    }
    return $false
}

# 注册响应体是否表明「已存在」← CollabAccountClient._ContainsAlreadyRegistered
function Test-AlreadyRegistered {
    param([string]$Body)
    if (-not $Body) { return $false }
    return ($Body -match 'already|已被使用|已被注册|已经存在')
}

# 登录失败响应体是否表明「已被停用」← CollabAccountClient._ContainsSuspended
function Test-Suspended {
    param([string]$Body)
    if (-not $Body) { return $false }
    return ($Body -match 'suspend|停用|禁用')
}

# GET 房主页面（首次建立 WebSession；localhost 默认绕过系统代理，对齐 UseProxy = false）
function Invoke-CollabGet {
    param([string]$Path)
    $url = 'http://localhost:' + $script:Forwards[0].Local + $Path
    try {
        if ($script:WebSession) {
            $resp = Invoke-WebRequest -Uri $url -WebSession $script:WebSession -TimeoutSec 10 -UseBasicParsing -ErrorAction Stop
        } else {
            $resp = Invoke-WebRequest -Uri $url -SessionVariable webSession -TimeoutSec 10 -UseBasicParsing -ErrorAction Stop
            $script:WebSession = $webSession
        }
        return @{ Ok = $true; Code = [int]$resp.StatusCode; Body = "$($resp.Content)"; SetCookie = ''; Error = '' }
    } catch {
        $code = 0
        try {
            if ($_.Exception.Response) { $code = [int]$_.Exception.Response.StatusCode }
        } catch { }
        return @{ Ok = $false; Code = $code; Body = ''; SetCookie = ''; Error = $_.Exception.Message }
    }
}

# POST 表单（/register /login）← CollabAccountClient.RegisterAsync / LoginAsync：
# 表单 _csrf/email/password、30 秒超时；4xx/5xx 不抛出，返回状态码与响应体
function Invoke-CollabPost {
    param([string]$Path, [hashtable]$Fields)
    if (-not $script:WebSession) { return @{ Ok = $false; Code = 0; Body = ''; SetCookie = ''; Error = '会话未建立' } }
    $url = 'http://localhost:' + $script:Forwards[0].Local + $Path
    try {
        $resp = Invoke-WebRequest -Uri $url -Method Post `
            -Headers @{ Accept = 'application/json' } -Body (ConvertTo-FormBody $Fields) -ContentType 'application/x-www-form-urlencoded' `
            -WebSession $script:WebSession -TimeoutSec 30 -UseBasicParsing -ErrorAction Stop
        return @{ Ok = $true; Code = [int]$resp.StatusCode; Body = "$($resp.Content)"; SetCookie = (Get-SetCookieHeader $resp); Error = '' }
    } catch {
        # 4xx/5xx：IWR 抛异常，从 Response 取状态码与响应体（PS 5.1 / 7 均兼容）
        $code = 0
        $body = ''
        try {
            $response = $_.Exception.Response
            if ($response) {
                $code = [int]$response.StatusCode
                if ($response -is [System.Net.HttpWebResponse]) {
                    # PS 5.1：WebException.Response
                    $stream = $response.GetResponseStream()
                    if ($stream) {
                        $reader = New-Object System.IO.StreamReader($stream)
                        $body = $reader.ReadToEnd()
                    }
                } else {
                    # PS 7：HttpResponseException.Response
                    $task = $response.Content.ReadAsStringAsync()
                    if ($task) { $body = "$($task.GetAwaiter().GetResult())" }
                }
            }
        } catch { }
        return @{ Ok = $false; Code = $code; Body = $body; SetCookie = ''; Error = $_.Exception.Message }
    }
}

# 配对失败（不回滚转发，对齐主程序 D4）：展示中文原因与重试按钮；
# 已注册成功的凭据仍展示在下方供手动登录（密码仅显示给本人，不落日志）
function Set-PairFailed {
    param([string]$Reason)
    $script:State = 'Ready'
    $script:PairStage = ''
    $script:PairError = $Reason
    $script:LabPairInfo.Text = '协作账号自动配对失败：' + $Reason
    $script:LabPairInfo.ForeColor = [System.Drawing.Color]::Firebrick
    $script:LabPairInfo.Visible = $true
    $script:BtnRetryPair.Visible = $true
    $script:BtnRetryPair.Enabled = $true
    if ($script:CollabEmail -and $script:CollabPassword) {
        $script:LabPairEmail.Text = $script:CollabEmail
        Hide-PairPassword
    }
    $script:LabStatus.Text = '已连接房主。请重试配对，或在浏览器中手动登录。'
    $script:LabStatus.ForeColor = [System.Drawing.Color]::Firebrick
    Write-Log ('协作账号配对失败：' + $Reason)
}

# 配对成功：展示协作账号凭据与复制按钮，提示浏览器登录页各粘贴一次、此后保持登录
function Complete-Pair {
    $script:State = 'Ready'
    $script:PairStage = ''
    $script:PairError = ''
    $script:LabPairEmail.Text = $script:CollabEmail
    Hide-PairPassword
    $script:LabPairInfo.Text = '打开协作页面即可进入项目列表。需要手动登录时可复制下方账号。'
    $script:LabPairInfo.ForeColor = [System.Drawing.SystemColors]::ControlText
    $script:LabPairInfo.Visible = $true
    $script:BtnRetryPair.Visible = $false
    $script:BtnRetryPair.Enabled = $false
    $script:LabStatus.Text = '已连接房主，协作账号已就绪。'
    $script:LabStatus.ForeColor = [System.Drawing.Color]::FromArgb(15,120,88)
    Write-Log ('协作账号配对完成：' + $script:CollabEmail)
}

# 复位配对状态与界面（断开/重开/出错时调用；不动 State，由调用方管理）
function Reset-PairState {
    $script:RetryPrevious = $false
    $script:ReusePrevious = $false
    $script:PairStage = ''
    $script:PairWaitTicks = 0
    $script:CsrfAttempts = 0
    $script:CsrfToken = ''
    $script:CollabEmail = ''
    $script:CollabPassword = ''
    $script:NeedRegister = $false
    $script:PairError = ''
    Clear-BrowserGrant
    $script:BrowserSid = ''
    $script:WebSession = $null
    if ($script:LabPairInfo) {
        $script:LabPairInfo.Text = ''
        $script:LabPairInfo.Visible = $false
    }
    if ($script:BtnRetryPair) {
        $script:BtnRetryPair.Visible = $false
        $script:BtnRetryPair.Enabled = $false
    }
    if ($script:LabPairEmail) { $script:LabPairEmail.Text = '' }
    if ($script:LabPairPassword) { $script:LabPairPassword.Text = '' }
}

# 从任意粘贴文本中提取邀请码并校验（与主程序 CollabCode.Find 逻辑一致）
function Find-InviteCode {
    param([string]$Text)
    if (-not $Text) { return $null }
    $m = [regex]::Match($Text, '(?i)(?:A/)?([2-9A-HJKMNP-Z]{4})[-\s]*([2-9A-HJKMNP-Z]{4})[-\s]*([2-9A-HJKMNP-Z]{4})[-\s]*([2-9A-HJKMNP-Z]{4})')
    if (-not $m.Success) { return $null }
    $digits = ($m.Groups[1].Value + $m.Groups[2].Value + $m.Groups[3].Value + $m.Groups[4].Value).ToUpperInvariant()
    if ($digits.Length -ne 16) { return $null }
    $sum = 0
    for ($i = 0; $i -lt 16; $i++) {
        $idx = $script:Alphabet.IndexOf($digits[$i])
        if ($idx -lt 0) { return $null }
        $sum += $idx * ($i + 1)
    }
    if (($sum % 31) -ne 0) { return $null }
    return $digits
}

# 生成队友侧 EasyTier 配置（与主程序 EasyTierConfig.ToToml 队友参数一致）
function New-GuestToml {
    $cred = Read-CollabCredential
    $script:GuestAddress = if ($cred) { $cred.Email } else {
        (ConvertTo-SanitizedName $script:TxtName.Text) + '.' + (Get-OrCreateGuestId) + '@' + $script:CollabDomain
    }
    # EasyTier 主机名最多 32 字节。长邮箱由房主根据实例标识和名称前缀查询。
    if ($script:GuestAddress -cmatch '^([a-z0-9._-]{1,32})\.([0-9a-f]{4})@collab\.ayaka\.local$') {
        $namePart = $Matches[1]
        $instanceId = $Matches[2]
        $hostname = if ($namePart.Length -le 23) { "ag1-$namePart.$instanceId" } else {
            "ag2-$instanceId-" + $namePart.Substring(0, 23)
        }
    } else {
        $hostname = $script:GuestPrefix + (Get-RandomHex 8)
    }
    $networkName = 'ayaka-collab-' + $script:InviteDigits.Substring(0, 8)
    $networkSecret = $script:InviteDigits.Substring(8)

    $sb = New-Object System.Text.StringBuilder
    [void]$sb.AppendLine('hostname = "' + $hostname + '"')
    [void]$sb.AppendLine('dhcp = true')
    [void]$sb.AppendLine('listeners = ["tcp://0.0.0.0:0", "udp://0.0.0.0:0"]')
    [void]$sb.AppendLine('tcp_whitelist = ["0"]')
    [void]$sb.AppendLine('udp_whitelist = []')
    [void]$sb.AppendLine()
    [void]$sb.AppendLine('[network_identity]')
    [void]$sb.AppendLine('network_name = "' + $networkName + '"')
    [void]$sb.AppendLine('network_secret = "' + $networkSecret + '"')
    [void]$sb.AppendLine()
    foreach ($node in $script:BuiltInNodes) {
        [void]$sb.AppendLine('[[peer]]')
        [void]$sb.AppendLine('uri = "' + $node + '"')
        [void]$sb.AppendLine()
    }
    [void]$sb.AppendLine('[flags]')
    [void]$sb.AppendLine('no_tun = true')
    [void]$sb.AppendLine('latency_first = true')
    [void]$sb.AppendLine('enable_kcp_proxy = true')
    [void]$sb.AppendLine('enable_quic_proxy = true')
    [void]$sb.AppendLine('data_compress_algo = 2')
    [void]$sb.AppendLine('private_mode = true')
    [void]$sb.AppendLine('p2p_only = false')
    return $sb.ToString()
}

# 调用 easytier-cli（本地 RPC），返回 @{ Ok; Output; Error }
function Invoke-EasyTierCli {
    param([string[]]$Arguments)
    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $script:CliExe
    $psi.Arguments = '-p 127.0.0.1:' + $script:RpcPort + ' ' + ($Arguments -join ' ')
    $psi.WorkingDirectory = Split-Path -Parent $script:CliExe
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    $psi.RedirectStandardOutput = $true
    $psi.RedirectStandardError = $true
    $psi.StandardOutputEncoding = [System.Text.Encoding]::UTF8
    $psi.StandardErrorEncoding = [System.Text.Encoding]::UTF8
    $cli = New-Object System.Diagnostics.Process
    $cli.StartInfo = $psi
    try {
        [void]$cli.Start()
    } catch {
        return @{ Ok = $false; Output = ''; Error = $_.Exception.Message }
    }
    $stdout = $cli.StandardOutput.ReadToEndAsync()
    $stderr = $cli.StandardError.ReadToEndAsync()
    if (-not $cli.WaitForExit(10000)) {
        try { $cli.Kill() } catch { }
        return @{ Ok = $false; Output = ''; Error = 'CLI 超时' }
    }
    $out = $stdout.Result
    $err = $stderr.Result
    if ($cli.ExitCode -ne 0) {
        return @{ Ok = $false; Output = $out; Error = $err.Trim() }
    }
    return @{ Ok = $true; Output = $out; Error = $err }
}

# 查询成员列表（peer）；失败返回 $null
function Get-Peers {
    $r = Invoke-EasyTierCli @('-o', 'json', 'peer')
    if (-not $r.Ok) { return $null }
    try {
        return ($r.Output.Trim() | ConvertFrom-Json)
    } catch {
        return $null
    }
}

# 已连接的公共节点数；失败返回 -1（与主程序语义一致）
function Get-ConnectedNodeCount {
    $r = Invoke-EasyTierCli @('-o', 'json', 'connector')
    if (-not $r.Ok) { return -1 }
    try {
        $items = @($r.Output.Trim() | ConvertFrom-Json)
        $count = 0
        foreach ($item in $items) {
            $status = "$($item.status)"
            if ($status -eq '0') { $count++ }
        }
        return $count
    } catch {
        return -1
    }
}

# 置为错误态：停进程、复位界面
function Set-Failed {
    param([string]$Reason)
    Reset-PairState   # 同步清理配对状态与界面（若配对进行中）
    Stop-Network -Quiet
    $script:LabNetwork.Text = ''
    $script:ComboLanguage.ClearLanguages()
    $script:LabAddress.Text = ''
    $script:State = 'Error'
    $script:LabStatus.Text = '加入失败：' + $Reason
    $script:LabStatus.ForeColor = [System.Drawing.Color]::Firebrick
    $script:BtnOpen.Enabled = $false
    Write-Log ('加入失败：' + $Reason)
}

# 停止网络组件并清理配置文件
function Stop-Network {
    param([switch]$Quiet)
    if ($script:CoreProcess) {
        try {
            if (-not $script:CoreProcess.HasExited) {
                $script:CoreProcess.Kill()
                $script:CoreProcess.WaitForExit(3000) | Out-Null
            }
        } catch { }
        try { $script:CoreProcess.Dispose() } catch { }
        $script:CoreProcess = $null
        if (-not $Quiet) { Write-Log '网络组件已停止' }
    }
    if ($script:ConfigPath -and (Test-Path -LiteralPath $script:ConfigPath)) {
        try { Remove-Item -LiteralPath $script:ConfigPath -Force } catch { }
    }
    $script:ConfigPath = ''
    $script:RpcPort = 0
    $script:HostInfo = $null
    $script:Forwards = @()
    $script:Languages = @()
    $script:HostMissCount = 0
}

# 复位到空闲态（断开按钮）
function Reset-ToIdle {
    Stop-Network
    Reset-PairState
    $script:State = 'Idle'
    $script:LabStatus.Text = ''
    $script:LabStatus.ForeColor = [System.Drawing.SystemColors]::ControlText
    $script:LabNetwork.Text = ''
    $script:LabAddress.Text = ''
    $script:ComboLanguage.ClearLanguages()
    $script:BtnOpen.Enabled = $false
}

# ============================================================
#  状态机（500ms 定时器驱动）
# ============================================================

function Update-StateMachine {
    $script:Tick++
    switch ($script:State) {
        'WaitCore' {
            # 等待 RPC 就绪（core 启动需要一点时间），随后进入寻主
            if ($script:CoreProcess.HasExited) {
                Set-Failed ('网络组件异常退出（退出码 ' + $script:CoreProcess.ExitCode + '）')
                return
            }
            if ($script:Tick -ge 2) {
                $script:State = 'FindHost'
                $script:FindAttempts = 0
                $script:LabStatus.Text = '正在寻找房主…（首次连接公共节点可能需要十几秒）'
            }
        }
        'FindHost' {
            if ($script:CoreProcess.HasExited) {
                Set-Failed ('网络组件异常退出（退出码 ' + $script:CoreProcess.ExitCode + '）')
                return
            }
            $script:FindAttempts++
            $peers = Get-Peers
            $hostPeer = $null
            if ($peers) {
                foreach ($p in @($peers)) {
                    if (-not $p.hostname) { continue }
                    if ($p.hostname.StartsWith($script:HostPrefix) -and $p.ipv4) {
                        $hostPeer = $p
                        break
                    }
                }
            }
            if ($hostPeer) {
                # 解码房主端口结构：ayaka-host-<主端口>-<语言数>
                $m = [regex]::Match($hostPeer.hostname, ('^' + [regex]::Escape($script:HostPrefix) + '(\d+)-(\d+)$'))
                if (-not $m.Success) {
                    Set-Failed ('房主端口信息解析失败：' + $hostPeer.hostname)
                    return
                }
                if (-not [int]::TryParse($m.Groups[1].Value, [ref]$script:MainPort) -or
                    -not [int]::TryParse($m.Groups[2].Value, [ref]$script:PortCount) -or
                    $script:MainPort -le 0 -or $script:MainPort -gt 65535 -or $script:PortCount -le 0 -or
                    $script:PortCount -gt 18 -or ($script:MainPort + $script:PortCount - 1) -gt 65535) {
                    Set-Failed ('房主端口信息非法：' + $hostPeer.hostname)
                    return
                }
                $script:HostInfo = @{
                    Hostname = $hostPeer.hostname
                    IPv4     = "$($hostPeer.ipv4)"
                }
                $script:State = 'Forward'
                $script:ForwardIndex = 0
                $script:ForwardRetry = 0
                $script:LabStatus.Text = '已找到房主，正在建立端口转发…'
                Write-Log ('找到房主：' + $hostPeer.hostname + '（' + $hostPeer.ipv4 + '），共 ' + $script:PortCount + ' 个端口')
                return
            }
            if ($script:FindAttempts -ge 60) {
                Set-Failed '未能找到房主（已等待 30 秒）。请确认邀请码正确且房主已开启协作。'
                return
            }
            if (($script:FindAttempts % 4) -eq 0) {
                $nodes = Get-ConnectedNodeCount
                if ($nodes -gt 0) {
                    $script:LabNetwork.Text = '已连接 ' + $nodes + ' 个公共中转节点，正在等待房主上线…'
                } else {
                    $script:LabNetwork.Text = '正在连接公共节点…（若长时间无进展请检查网络或放行防火墙）'
                }
            }
        }
        'Forward' {
            if ($script:CoreProcess.HasExited) {
                Set-Failed ('网络组件异常退出（退出码 ' + $script:CoreProcess.ExitCode + '）')
                return
            }
            $i = $script:ForwardIndex
            $remotePort = $script:MainPort + $i
            # 本地沿用房主同端口号（浏览器地址与房主一致）；被占用时改用空闲端口
            $localPort = $remotePort
            if (-not (Test-LocalPortFree $remotePort)) { $localPort = Get-FreePort }
            $target = $script:HostInfo.IPv4 + ':' + $remotePort
            $bind = '127.0.0.1:' + $localPort
            $r = Invoke-EasyTierCli @('port-forward', 'add', 'tcp', $bind, $target)
            if ($r.Ok) {
                Write-Log ('端口转发：127.0.0.1:' + $localPort + ' → ' + $target)
                $script:Forwards += @{ Local = $localPort; Remote = $remotePort }
                $script:ForwardIndex++
                $script:ForwardRetry = 0
            } else {
                $script:ForwardRetry++
                Write-Log ('端口转发失败（' + $bind + ' → ' + $target + '，第 ' + $script:ForwardRetry + ' 次）：' + $r.Error)
                if ($script:ForwardRetry -ge 3) {
                    Set-Failed ('端口转发建立失败（远程端口 ' + $remotePort + '），请重试')
                    return
                }
            }
            if ($script:ForwardIndex -ge $script:PortCount) {
                $script:State = 'Probe'
                $script:ProbeIndex = 0
                $script:LabStatus.Text = '正在探测服务语言…'
            }
        }
        'Probe' {
            # 主端口固定为 English；其余端口读取 /login 页面的 lang 属性
            $i = $script:ProbeIndex
            $forward = $script:Forwards[$i]
            if ($i -eq 0) {
                $script:Languages += @{ Name = 'English'; LocalPort = $forward.Local }
            } else {
                $name = $null
                try {
                    $resp = Invoke-WebRequest -Uri ('http://localhost:' + $forward.Local + '/login') -TimeoutSec 3 -UseBasicParsing
                    $m = [regex]::Match($resp.Content, '<html[^>]*\blang\s*=\s*"([a-zA-Z\-]+)"')
                    if ($m.Success) { $name = $m.Groups[1].Value }
                } catch { }
                if ($name) {
                    # 已知语言代码转显示名（与主程序 SupportedLanguages 的自称对齐）
                    switch ($name.ToLowerInvariant().Split('-')[0]) {
                        'zh'      { if ($name -eq 'zh-tw') { $name = '繁體中文' } else { $name = '简体中文' } }
                        'cs'      { $name = 'Čeština' }
                        'da'      { $name = 'Dansk' }
                        'fi'      { $name = 'Suomi' }
                        'nl'      { $name = 'Nederlands' }
                        'no'      { $name = 'Norsk' }
                        'pl'      { $name = 'Polski' }
                        'sv'      { $name = 'Svenska' }
                        'tr'      { $name = 'Türkçe' }
                        'en'      { $name = 'English' }
                        'ja'      { $name = '日本語' }
                        'fr'      { $name = 'Français' }
                        'de'      { $name = 'Deutsch' }
                        'ru'      { $name = 'Русский' }
                        'es'      { $name = 'Español' }
                        'pt'      { $name = 'Português' }
                        'ko'      { $name = '한국어' }
                        'it'      { $name = 'Italiano' }
                        default   { }
                    }
                    $script:Languages += @{ Name = $name; LocalPort = $forward.Local }
                }
            }
            $script:ProbeIndex++
            if ($script:ProbeIndex -ge $script:Forwards.Count) {
                # 转发与探测全部就绪：进入自动配对阶段（配对失败不回滚转发，对齐主程序 D4）
                $script:State = 'Pair'
                $script:Tick = 0
                $script:PairStage = 'Prepare'
                $script:PairWaitTicks = 0
                $script:CsrfAttempts = 0
                $script:PairError = ''
                $main = $script:Forwards[0].Local
                $script:LabStatus.Text = '已加入协作，正在自动创建协作账号…'
                $script:LabStatus.ForeColor = [System.Drawing.Color]::FromArgb(15,120,88)
                $script:LabAddress.Text = 'http://127.0.0.1:' + $main
                $script:LabNetwork.Text = ''
                $script:ComboLanguage.ClearLanguages()
                foreach ($item in $script:Languages) { [void]$script:ComboLanguage.Items.Add($item.Name) }
                $script:ComboLanguage.SelectedIndex = 0
                $script:BtnOpen.Enabled = $false
                Write-Log '端口转发与语言探测完成，开始自动配对协作账号'
            }
        }
        'Pair' {
            # 自动配对子状态机（对齐主程序 CollabSession.RunPairingAsync；失败不回滚转发）
            if ($script:CoreProcess.HasExited) {
                Set-Failed '网络组件意外退出，协作已中断'
                return
            }
            if ($script:PairWaitTicks -gt 0) {
                $script:PairWaitTicks--   # CSRF 预热重试退避（500ms × 4 = 2 秒）
                return
            }
            switch ($script:PairStage) {
                'Prepare' {
                    # 查既有凭据：同码复用直接登录不开户；损坏/解密失败按无凭据重新开户
                    $cred = Read-CollabCredential
                    if (-not $cred -or $script:RetryPrevious) {
                        # 模态对话框会泵送消息，避免定时器在等待确认时再次进入 Prepare。
                        $script:PairStage = 'Confirm'
                        $exclude = if ($cred) { $cred.Password } else { '' }
                        $previous = Select-PreviousCredential $script:GuestAddress $exclude
                        if ($script:State -ne 'Pair') { return }
                        if ($previous) {
                            $cred = $previous
                            $script:ReusePrevious = $true
                        }
                        $script:RetryPrevious = $false
                    }
                    if ($cred) {
                        $script:CollabEmail = $cred.Email
                        $script:CollabPassword = $cred.Password
                        $script:NeedRegister = $false
                        Write-Log ('使用已保存的协作账号登录：' + $script:CollabEmail)
                    } else {
                        # 无凭据：清洗显示名 + 实例标识组成协作邮箱，随机密码开户（显示名留空回退 guest）
                        $script:CollabEmail = $script:GuestAddress
                        $script:CollabPassword = New-CollabPassword
                        $script:NeedRegister = $true
                    }
                    $script:CsrfAttempts = 0
                    $script:PairStage = 'Csrf'
                }
                'Csrf' {
                    # GET /login 解析 CSRF（← CollabAccountClient._GetCsrfTokenAsync：预热重试 5 次 × 2 秒）
                    $r = Invoke-CollabGet '/login'
                    $token = $null
                    if ($r.Ok) {
                        $m = [regex]::Match($r.Body, 'ol-csrfToken" content="([^"]+)"')
                        if ($m.Success) { $token = $m.Groups[1].Value }
                    }
                    if ($token) {
                        $script:CsrfToken = $token
                        if ($script:NeedRegister) { $script:PairStage = 'Register' } else { $script:PairStage = 'Login' }
                        return
                    }
                    if ($r.Code -eq 0) {
                        Set-PairFailed ('无法连接房主服务（http://localhost:' + $script:Forwards[0].Local + '）：协作转发可能已中断。请确认房主仍在线、网络正常后重试。')
                        return
                    }
                    $script:CsrfAttempts++
                    if ($script:CsrfAttempts -ge 5) {
                        Set-PairFailed ('房主服务已响应但尚未就绪：未能获取登录页的 CSRF 令牌（HTTP ' + $r.Code + '）。服务可能正在预热，请稍候点击「重试配对」。')
                        return
                    }
                    Write-Log ('房主登录页尚未就绪（第 ' + $script:CsrfAttempts + '/5 次探测失败），2 秒后重试')
                    $script:PairWaitTicks = 4
                }
                'Register' {
                    $r = Invoke-CollabPost '/register' @{ _csrf = $script:CsrfToken; email = $script:CollabEmail; password = $script:CollabPassword }
                    if ($r.Code -eq 0) {
                        Set-PairFailed '无法连接房主服务：协作转发可能已中断。请确认房主仍在线、网络正常后重试。'
                        return
                    }
                    if ($r.Code -eq 200) {
                        # 注册成功：立即保存凭据（对齐主程序——此后重试只登录不开户）
                        try {
                            Write-CollabCredential -Email $script:CollabEmail -Password $script:CollabPassword
                        } catch {
                            Set-PairFailed ('保存协作账号凭据失败：' + $_.Exception.Message + '。请检查目录读写权限后点击「重试配对」。')
                            return
                        }
                        Write-Log ('协作账号注册成功：' + $script:CollabEmail)
                        $script:NeedRegister = $false
                        $script:CsrfAttempts = 0
                        $script:PairStage = 'Csrf'   # 登录前重新获取 CSRF（对齐 LoginAsync 独立取令牌）
                        return
                    }
                    if (($r.Code -eq 400 -or $r.Code -eq 409 -or $r.Code -eq 422) -and (Test-AlreadyRegistered $r.Body)) {
                        Set-PairFailed ('协作账号 ' + $script:CollabEmail + ' 已在房主服务端存在，但本机没有它的登录凭据，无法自动登录。可任选其一：①联系房主在「账号中心」重置该账号密码；②修改显示名重新开户。')
                        return
                    }
                    if ($r.Code -eq 400 -or $r.Code -eq 409 -or $r.Code -eq 422) {
                        Set-PairFailed ('注册协作账号 ' + $script:CollabEmail + ' 失败（HTTP ' + $r.Code + '）。')
                        return
                    }
                    Set-PairFailed ('房主服务尚未就绪（HTTP ' + $r.Code + '），请稍候点击「重试配对」。')
                }
                'Login' {
                    $r = Invoke-CollabPost '/login' @{ _csrf = $script:CsrfToken; email = $script:CollabEmail; password = $script:CollabPassword }
                    if ($r.Code -eq 0) {
                        Set-PairFailed '无法连接房主服务：协作转发可能已中断。请确认房主仍在线、网络正常后重试。'
                        return
                    }
                    # 成功判定只认本次响应下发的非空 overleaf.sid（禁止复用陈旧会话）
                    if ($r.Code -eq 200 -and (Test-ResponseSetsSid $r.SetCookie)) {
                        $redirect = ''
                        try { $redirect = ($r.Body | ConvertFrom-Json).redir } catch { }
                        $uri = [uri]('http://localhost:' + $script:Forwards[0].Local + '/project')
                        $sid = $script:WebSession.Cookies.GetCookies($uri)['overleaf.sid']
                        if ($redirect -eq '/project' -and $sid -and $sid.Value) {
                            if ($script:ReusePrevious) {
                                try {
                                    Write-CollabCredential -Email $script:CollabEmail -Password $script:CollabPassword
                                } catch {
                                    Set-PairFailed ('保存协作账号凭据失败：' + $_.Exception.Message)
                                    return
                                }
                            }
                            $script:BrowserSid = $sid.Value
                            Complete-Pair
                            return
                        }
                    }
                    if ($r.Code -in 200,401,403 -and (Test-Suspended $r.Body)) {
                        Set-PairFailed ('协作账号 ' + $script:CollabEmail + ' 登录失败（HTTP ' + $r.Code + '）：该账号已被房主停用。请联系房主在「账号中心」启用该账号后重试。')
                        return
                    }
                    if ($r.Code -eq 429) {
                        Set-PairFailed '协作登录请求过于频繁（HTTP 429），请稍后重试配对。'
                        return
                    }
                    if ($r.Code -ne 401) {
                        Set-PairFailed ('未能建立协作登录会话（HTTP ' + $r.Code + '），请检查房主服务后重试配对。')
                        return
                    }
                    $script:RetryPrevious = $true
                    Set-PairFailed ('协作账号 ' + $script:CollabEmail + ' 登录失败（HTTP ' + $r.Code + '）。若房主换过邀请码，请重试配对并确认旧账号。否则请向房主核实账号状态。')
                }
                default { }
            }
        }
        'Ready' {
            if ($script:CoreProcess.HasExited) {
                Set-Failed '网络组件意外退出，协作已中断'
                return
            }
            # 每 2 秒（4 tick）刷新一次成员/节点状态
            if (($script:Tick % 4) -ne 0) { return }
            $nodes = Get-ConnectedNodeCount
            $peers = Get-Peers
            $hostPeer = $null
            $memberCount = 0
            if ($peers) {
                foreach ($p in @($peers)) {
                    if (-not $p.ipv4) { continue }
                    if ("$($p.cost)" -eq 'Local') { continue }
                    $memberCount++
                    if ($p.hostname -and $p.hostname.StartsWith($script:HostPrefix)) { $hostPeer = $p }
                }
            }
            if ($hostPeer) {
                $script:HostMissCount = 0
                $link = '中继'
                if ("$($hostPeer.cost)" -eq 'p2p') { $link = '直连' }
                $lat = '—'
                $latRaw = "$($hostPeer.lat_ms)"
                $latVal = 0.0
                if ([double]::TryParse($latRaw, [System.Globalization.NumberStyles]::Float, [System.Globalization.CultureInfo]::InvariantCulture, [ref]$latVal)) {
                    $lat = '{0:0}ms' -f $latVal
                }
                $script:LabNetwork.Text = ('已连接 {0} 个公共节点 · 网络 {1} 位成员 · 房主 {2}（{3}）· {4} · {5}' -f `
                    $nodes, $memberCount, $hostPeer.hostname, $hostPeer.ipv4, $link, $lat)
            } else {
                $script:HostMissCount++
                $script:LabNetwork.Text = ('已连接 {0} 个公共节点 · 暂时未发现房主成员（重连中…）' -f $nodes)
                if ($script:HostMissCount -ge 5) {
                    Write-Log '连续 10 秒未发现房主成员，可能已掉线'
                }
            }
        }
        default { }
    }
}

# ============================================================
#  界面
# ============================================================

Add-Type -AssemblyName System.Windows.Forms
Add-Type -AssemblyName System.Drawing

# 标准版沿用系统的键盘导航和菜单行为，背景、边线与箭头统一抗锯齿绘制。
Add-Type -ReferencedAssemblies System.Windows.Forms,System.Drawing -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

public static class AyakaSurface {
    public static readonly Color Blue = Color.FromArgb(0, 145, 220);
    public static readonly Color Line = Color.FromArgb(129, 209, 249);
    public static readonly Color Hover = Color.FromArgb(226, 245, 255);
    public static readonly Color Ink = Color.FromArgb(18, 68, 96);

    public static void Background(Graphics g, Control c) {
        var form = c.FindForm();
        if (form == null || form.ClientSize.Height == 0) return;
        var bounds = form.ClientRectangle;
        if (c != form) bounds.Offset(-c.Left, -c.Top);
        using (var brush = new LinearGradientBrush(bounds, Color.White, Color.White, 20f)) {
            brush.InterpolationColors = new ColorBlend {
                Positions = new[] { 0f, .65f, 1f },
                Colors = new[] { Color.FromArgb(165,212,255), Color.FromArgb(223,243,255), Color.FromArgb(144,222,244) }
            };
            g.FillRectangle(brush, c.ClientRectangle);
        }
    }

    public static GraphicsPath Shape(RectangleF r, float radius) {
        var p = new GraphicsPath();
        float d = Math.Min(2 * radius, Math.Min(r.Width, r.Height));
        p.AddArc(r.Left, r.Top, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }

    public static void Paint(Graphics g, Control c, Color fill, Color line, int radius) {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        var rect = new RectangleF(1, 1, c.Width - 2, c.Height - 2);
        using (var shape = Shape(rect, radius))
        using (var brush = new SolidBrush(fill))
        using (var pen = new Pen(line)) {
            g.FillPath(brush, shape);
            g.DrawPath(pen, shape);
        }
    }
}

public sealed class AyakaCard : Panel {
    public AyakaCard() { DoubleBuffered = true; ResizeRedraw = true; }
    protected override void OnPaintBackground(PaintEventArgs e) {
        AyakaSurface.Background(e.Graphics, this);
        AyakaSurface.Paint(e.Graphics, this, BackColor, BackColor, 14);
    }
}

public sealed class AyakaPill : Label {
    protected override void OnPaintBackground(PaintEventArgs e) {
        e.Graphics.Clear(Parent.BackColor);
        AyakaSurface.Paint(e.Graphics, this, BackColor, BackColor, Height / 2);
    }
}

public sealed class AyakaField : Panel {
    public AyakaField() { DoubleBuffered = true; }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent.BackColor);
        AyakaSurface.Paint(e.Graphics, this, Color.White, ContainsFocus ? AyakaSurface.Blue : AyakaSurface.Line, 10);
    }
    protected override void OnEnter(EventArgs e) { base.OnEnter(e); Invalidate(); }
    protected override void OnLeave(EventArgs e) { base.OnLeave(e); Invalidate(); }
}

public class AyakaButton : Button {
    protected bool Hovered;
    protected virtual bool Expanded { get { return false; } }
    protected virtual int ArrowWidth { get { return 0; } }
    public AyakaButton() { DoubleBuffered = true; }
    protected override void OnMouseEnter(EventArgs e) { Hovered = true; base.OnMouseEnter(e); Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { Hovered = false; base.OnMouseLeave(e); Invalidate(); }
    protected override void OnPaint(PaintEventArgs e) {
        var g = e.Graphics;
        // 控件四角透出父级卡片，日志按钮则使用窗体的渐变背景。
        if (Parent is Form) AyakaSurface.Background(g, this);
        else g.Clear(Parent.BackColor);
        bool hot = Enabled && (Hovered || Focused || Expanded);
        var border = !Enabled ? Color.FromArgb(173,190,200) : hot ? AyakaSurface.Blue : FlatAppearance.BorderColor;
        var fill = !Enabled ? Color.FromArgb(242,246,249) : hot ? AyakaSurface.Hover : BackColor;
        AyakaSurface.Paint(g, this, fill, border, ArrowWidth > 0 ? 12 : 10);
        var label = ClientRectangle;
        var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine |
            TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
        if (ArrowWidth == 0) flags |= TextFormatFlags.HorizontalCenter;
        else { label.X += 11; label.Width -= ArrowWidth + 11; }
        TextRenderer.DrawText(g, Text, Font, label, Enabled ? ForeColor : Color.FromArgb(134,151,164), flags);
        if (Focused && ShowFocusCues) {
            using (var path = AyakaSurface.Shape(new RectangleF(3, 3, Width - 6, Height - 6), 8))
            using (var pen = new Pen(AyakaSurface.Blue) { DashStyle = DashStyle.Dot }) g.DrawPath(pen, path);
        }
    }
}

public sealed class AyakaLanguagePicker : AyakaButton {
    readonly ContextMenuStrip menu = new ContextMenuStrip();
    readonly List<string> items = new List<string>();
    int selected = -1;
    public event EventHandler SelectedIndexChanged;
    public List<string> Items { get { return items; } }
    public int SelectedIndex {
        get { return selected; }
        set {
            if (value < -1 || value >= items.Count) throw new ArgumentOutOfRangeException("value");
            selected = value;
            Text = value < 0 ? "" : items[value];
            Invalidate();
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }
    }
    public void ClearLanguages() { menu.Close(); items.Clear(); SelectedIndex = -1; }
    protected override bool Expanded { get { return menu.Visible; } }
    protected override int ArrowWidth { get { return 34; } }
    public AyakaLanguagePicker() {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderColor = AyakaSurface.Line;
        BackColor = Color.FromArgb(250, 253, 255);
        ForeColor = AyakaSurface.Ink;
        Cursor = Cursors.Hand;
        AccessibleName = "协作页面语言";
        AccessibleRole = AccessibleRole.ComboBox;
        menu.AutoSize = false;
        menu.ShowImageMargin = false;
        menu.ShowCheckMargin = false;
        menu.Renderer = new LanguageRenderer();
        menu.Closed += delegate { Invalidate(); };
        menu.SizeChanged += delegate {
            using (var path = AyakaSurface.Shape(menu.ClientRectangle, 12)) menu.Region = new Region(path);
        };
    }
    protected override void OnPaint(PaintEventArgs e) {
        base.OnPaint(e);
        var g = e.Graphics;
        float x = Width - 19, y = Height / 2f;
        float d = Expanded ? -2.25f : 2.25f;
        using (var pen = new Pen(AyakaSurface.Blue, 2)) {
            pen.StartCap = pen.EndCap = LineCap.Round;
            pen.LineJoin = LineJoin.Round;
            g.DrawLines(pen, new[] { new PointF(x-5,y-d),new PointF(x,y+d),new PointF(x+5,y-d) });
        }
    }
    protected override bool ProcessCmdKey(ref Message msg, Keys key) {
        if (key == Keys.F4 || key == (Keys.Alt | Keys.Down)) { PerformClick(); return true; }
        if ((key == Keys.Down || key == Keys.Up) && items.Count > 0) {
            SelectedIndex = Math.Max(0, Math.Min(items.Count-1, selected + (key == Keys.Down ? 1 : -1)));
            return true;
        }
        return base.ProcessCmdKey(ref msg, key);
    }
    protected override void OnClick(EventArgs e) {
        if (items.Count == 0) return;
        if (menu.Visible) { menu.Close(); return; }
        while (menu.Items.Count > 0) menu.Items[0].Dispose();
        menu.Font = Font;
        int h = Math.Max(32, Font.Height + 12);
        int limit = Math.Max(1, (Screen.FromControl(this).WorkingArea.Height - 40) / h);
        menu.Size = new Size(Width, Math.Min(limit, items.Count) * h + menu.Padding.Vertical);
        for (int i = 0; i < items.Count; i++) {
            int index = i;
            var row = new ToolStripMenuItem(items[i]) {
                Checked = i == selected, AutoSize = false, Size = new Size(Width, h),
                Margin = Padding.Empty, ForeColor = AyakaSurface.Ink
            };
            row.Click += delegate { SelectedIndex = index; };
            menu.Items.Add(row);
        }
        menu.Show(this, new Point(0, Height + 4));
        if (selected >= 0) menu.Items[selected].Select();
        Invalidate();
    }
    protected override void Dispose(bool disposing) {
        if (disposing) menu.Dispose();
        base.Dispose(disposing);
    }
    sealed class LanguageRenderer : ToolStripRenderer {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e) {
            AyakaSurface.Paint(e.Graphics, e.ToolStrip, Color.White, AyakaSurface.Line, 12);
        }
        protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e) {
            var row = (ToolStripMenuItem)e.Item;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            if (row.Selected || row.Checked) {
                using (var p = AyakaSurface.Shape(new RectangleF(5,2,row.Width-10,row.Height-4),8))
                using (var b = new SolidBrush(row.Selected ? AyakaSurface.Hover : Color.FromArgb(240,249,255)))
                    e.Graphics.FillPath(b,p);
            }
            if (row.Checked) {
                int x = row.Width - 19, y = row.Height / 2;
                using (var pen = new Pen(AyakaSurface.Blue,2)) {
                    pen.LineJoin = LineJoin.Round;
                    e.Graphics.DrawLines(pen,new[] { new Point(x-6,y),new Point(x-2,y+4),new Point(x+5,y-4) });
                }
            }
        }
        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) {
            var row = (ToolStripMenuItem)e.Item;
            TextRenderer.DrawText(e.Graphics, row.Text, row.Font, new Rectangle(11,0,row.Width-42,row.Height),
                row.Checked ? AyakaSurface.Blue : AyakaSurface.Ink, TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }
}
'@

# ---- 统一视觉：与启动器一致的扁平卡片风格 ----
$script:UiAccent = [System.Drawing.Color]::FromArgb(0, 119, 190)        # 主题蓝
$script:UiBorder = [System.Drawing.Color]::FromArgb(202, 228, 242)
$script:UiText = [System.Drawing.Color]::FromArgb(18, 68, 96)
$script:UiMuted = [System.Drawing.Color]::FromArgb(60, 99, 120)
$script:UiFormBg = [System.Drawing.Color]::FromArgb(236, 246, 253)

function New-UiCard([int]$X, [int]$Y, [int]$W, [int]$H, [string]$Title) {
    $card = New-Object AyakaCard
    $card.Bounds = New-Object System.Drawing.Rectangle($X, $Y, $W, $H)
    $card.BackColor = [Drawing.Color]::FromArgb(242,249,252)
    if ($Title) {
        $t = New-Object System.Windows.Forms.Label
        $t.Text = $Title
        $t.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 10.5, [System.Drawing.FontStyle]::Bold)
        $t.ForeColor = $script:UiText
        $t.BackColor = [System.Drawing.Color]::Transparent
        $t.Bounds = New-Object System.Drawing.Rectangle(16, 12, ($W - 32), 22)
        [void]$card.Controls.Add($t)
    }
    return $card
}

function New-UiButton([string]$Text, [int]$X, [int]$Y, [int]$W, [int]$H, [bool]$Primary) {
    $b = New-Object AyakaButton
    $b.Text = $Text
    $b.Bounds = New-Object System.Drawing.Rectangle($X, $Y, $W, $H)
    $b.FlatStyle = [System.Windows.Forms.FlatStyle]::Flat
    $b.UseVisualStyleBackColor = $false
    $b.Cursor = [System.Windows.Forms.Cursors]::Hand
    $b.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 9.5)
    $b.BackColor = [Drawing.Color]::FromArgb(247,252,255)
    $b.ForeColor = if ($Primary) { $script:UiAccent } else { $script:UiText }
    $b.FlatAppearance.BorderColor = if ($Primary) { $script:UiAccent } else { $script:UiBorder }
    return $b
}

function New-UiInput([int]$X, [int]$Y, [int]$W, [int]$H, [string]$FontName, [double]$FontSize) {
    $panel = New-Object AyakaField
    $panel.Bounds = New-Object System.Drawing.Rectangle($X, $Y, $W, $H)
    $panel.BackColor = [System.Drawing.Color]::White
    $tb = New-Object System.Windows.Forms.TextBox
    $tb.BorderStyle = [System.Windows.Forms.BorderStyle]::None
    $tb.Font = New-Object System.Drawing.Font($FontName, $FontSize)
    $tb.BackColor = [System.Drawing.Color]::White
    $tb.Bounds = New-Object System.Drawing.Rectangle(8, 6, ($W - 16), 20)
    [void]$panel.Controls.Add($tb)
    $panel.Tag = @{ TextBox = $tb }
    return $panel
}

function New-UiLabel($Parent, [string]$Text, [int]$X, [int]$Y, [int]$W, [int]$H) {
    $label = New-Object System.Windows.Forms.Label
    $label.Text = $Text
    $label.ForeColor = $script:UiMuted
    $label.Bounds = New-Object System.Drawing.Rectangle($X, $Y, $W, $H)
    $label.AutoEllipsis = $true
    $label.UseMnemonic = $false
    $Parent.Controls.Add($label)
    return $label
}

$form = New-Object System.Windows.Forms.Form
$form.Text = 'Ayaka 协作轻量端 v' + $script:Version
$form.FormBorderStyle = [System.Windows.Forms.FormBorderStyle]::None
$form.MaximizeBox = $false
$form.AutoScroll = $false
$form.StartPosition = [System.Windows.Forms.FormStartPosition]::CenterScreen
$form.BackColor = $script:UiFormBg
$form.Font = New-Object System.Drawing.Font('Microsoft YaHei UI', 9.5)
$form.ForeColor = $script:UiText
$form.SuspendLayout()
$form.Add_Paint({ param($s,$e) [AyakaSurface]::Background($e.Graphics,$s) })
$titleBar = New-Object Windows.Forms.Panel
$titleBar.Bounds = New-Object Drawing.Rectangle(0,0,640,48)
$titleBar.BackColor = [Drawing.Color]::FromArgb(0,179,249)
$form.Controls.Add($titleBar)
$brand = New-UiLabel $titleBar 'Ayaka' 18 0 130 48
$brand.TextAlign = 'MiddleLeft'
$brand.Font = New-Object System.Drawing.Font('Segoe UI',13)
$brand.ForeColor = [Drawing.Color]::White
$pill = New-Object AyakaPill
$pill.Text = '协作轻量端'
$pill.Bounds = New-Object Drawing.Rectangle(268,9,104,30)
$titleBar.Controls.Add($pill)
$pill.BackColor = [Drawing.Color]::White
$pill.ForeColor = $script:UiAccent
$pill.TextAlign = 'MiddleCenter'
foreach ($surface in @($titleBar, $brand, $pill)) {
    $surface.Add_MouseDown({
        param($s,$e)
        if ($e.Button -eq 'Left') { $script:DragOffset = $form.PointToClient([Windows.Forms.Cursor]::Position) }
    })
    $surface.Add_MouseMove({
        param($s,$e)
        if ($e.Button -eq 'Left' -and $script:DragOffset) {
            $pos = [Windows.Forms.Cursor]::Position
            $form.Location = New-Object Drawing.Point(($pos.X-$script:DragOffset.X),($pos.Y-$script:DragOffset.Y))
        }
    })
    $surface.Add_MouseUp({ $script:DragOffset = $null })
}
$minimize = New-UiLabel $titleBar '−' 566 6 34 36
$close = New-UiLabel $titleBar '×' 600 6 34 36
foreach ($control in @($minimize,$close)) {
    $control.Font = New-Object Drawing.Font('Segoe UI',15)
    $control.ForeColor = [Drawing.Color]::White
    $control.TextAlign = 'MiddleCenter'
    $control.Cursor = [Windows.Forms.Cursors]::Hand
    $control.Add_MouseEnter({param($s,$e) $s.BackColor = [Drawing.Color]::FromArgb(0,156,224)})
    $control.Add_MouseLeave({param($s,$e) $s.BackColor = $titleBar.BackColor})
}
$minimize.Add_Click({ $form.WindowState = 'Minimized' })
$close.Add_Click({ $form.Close() })

$updateLink = New-UiLabel $titleBar '检查更新' 388 6 170 36
$updateLink.ForeColor = [Drawing.Color]::White
$updateLink.TextAlign = 'MiddleCenter'
$updateLink.Cursor = [Windows.Forms.Cursors]::Hand
$updateTip = New-Object Windows.Forms.ToolTip
$updateTip.SetToolTip($updateLink, "当前版本 $script:Version，点击检查 GitHub Releases")
$script:UpdateTarget = ''
$script:UpdateRead = $null
$script:InstallingUpdate = $false
function Start-LiteUpdate {
    if ($script:UpdateRead) { return }
    if ($script:UpdateTarget -and $script:State -notin @('Idle','Error')) {
        [void][Windows.Forms.MessageBox]::Show($form, '请先断开协作，再更新轻量端。', '在线更新')
        return
    }
    $info = New-Object Diagnostics.ProcessStartInfo
    $info.FileName = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardOutput = $true
    $info.Arguments = '-NoProfile -NonInteractive -ExecutionPolicy Bypass -File "' +
        (Join-Path $script:BaseDir 'Update-CollabLite.ps1') + '" -Flavor PowerShell -Current ' + $script:Version
    $updateLink.Text = '检查更新中…'
    if ($script:UpdateTarget) {
        $info.Arguments += " -Target $script:UpdateTarget -ParentId $PID"
        $updateLink.Text = '下载校验中…'
        $script:InstallingUpdate = $true
        $script:BtnJoin.Enabled = $false
    }
    try {
        $script:UpdateProcess = [Diagnostics.Process]::Start($info)
        $script:UpdateRead = $script:UpdateProcess.StandardOutput.ReadLineAsync()
    } catch {
        $updateLink.Text = '更新失败 · 重试'
        $script:InstallingUpdate = $false
        $script:LayoutKey = ''
    }
}
function Receive-LiteUpdate {
    if (!$script:UpdateRead -or !$script:UpdateRead.IsCompleted) { return }
    $line = $script:UpdateRead.Result
    $script:UpdateRead = $null
    $script:UpdateProcess.Dispose()
    if ($line -eq 'READY' -and $script:InstallingUpdate) { $form.Close(); return }
    $script:InstallingUpdate = $false
    $script:LayoutKey = ''
    $script:UpdateTarget = ''
    if ($line -match '^NEW (\d+\.\d+\.\d+)$') {
        $script:UpdateTarget = $Matches[1]
        $updateLink.Text = "更新至 $script:UpdateTarget"
        $updateTip.SetToolTip($updateLink, "当前版本 $script:Version，断开协作后点击下载、校验并重启")
    } else {
        $updateTip.SetToolTip($updateLink, "当前版本 $script:Version，点击重新检查")
        $updateLink.Text = switch ($line) {
            'LATEST' { '已是最新' }
            'MISSING' { '暂无对应包' }
            default { '更新失败 · 重试' }
        }
    }
    Write-Log ('在线更新 ' + $updateLink.Text)
}
$updateLink.Add_Click({ Start-LiteUpdate })

$cardJoin = New-UiCard 12 60 616 140 '加入协作'
$form.Controls.Add($cardJoin)
$null = New-UiLabel $cardJoin '房主邀请码' 16 42 260 20
$null = New-UiLabel $cardJoin '显示名（选填）' 346 42 170 20
$wrapCode = New-UiInput 16 65 250 32 'Consolas' 11
$script:TxtCode = $wrapCode.Tag.TextBox
$cardJoin.Controls.Add($wrapCode)
$btnPaste = New-UiButton '粘贴' 274 65 60 32 $false
$btnPaste.Add_Click({
    try { $script:TxtCode.Text = [System.Windows.Forms.Clipboard]::GetText().Trim() }
    catch { Write-Log '无法读取剪贴板，请手动输入邀请码。' }
})
$cardJoin.Controls.Add($btnPaste)
$wrapName = New-UiInput 346 65 130 32 'Microsoft YaHei UI' 9.5
$script:TxtName = $wrapName.Tag.TextBox
$cardJoin.Controls.Add($wrapName)
$script:BtnJoin = New-UiButton '加入协作' 484 65 116 32 $true
$script:BtnJoin.Add_Click({
    try { OnJoinClick }
    catch { Set-Failed $_.Exception.Message }
    Sync-Ui
})
$cardJoin.Controls.Add($script:BtnJoin)
$null = New-UiLabel $cardJoin '请妥善保管邀请码。加入后将自动配对协作账号，显示名留空时使用 guest。' 16 108 584 24

$cardStatus = New-UiCard 12 60 616 140 '连接状态'
$form.Controls.Add($cardStatus)
$script:LabStatus = New-UiLabel $cardStatus '' 16 40 492 24
$script:LabNetwork = New-UiLabel $cardStatus '' 16 67 584 22
$btnDisconnect = New-UiButton '断开' 516 16 84 30 $false
$btnDisconnect.Add_Click({ Reset-ToIdle; Sync-Ui })
$cardStatus.Controls.Add($btnDisconnect)
$script:ComboLanguage = New-Object AyakaLanguagePicker
$script:ComboLanguage.Bounds = New-Object System.Drawing.Rectangle(16,92,150,34)
$script:ComboLanguage.Add_SelectedIndexChanged({
    $i = $script:ComboLanguage.SelectedIndex
    if ($i -ge 0 -and $i -lt $script:Languages.Count) {
        $script:LabAddress.Text = 'http://127.0.0.1:' + $script:Languages[$i].LocalPort
    }
})
$cardStatus.Controls.Add($script:ComboLanguage)
$script:LabAddress = New-UiLabel $cardStatus '' 182 99 264 25
$script:LabAddress.Font = New-Object System.Drawing.Font('Consolas', 10.5)
$script:LabAddress.ForeColor = $script:UiAccent
$script:BtnOpen = New-UiButton '打开协作页面' 454 92 146 34 $true
$script:BtnOpen.Add_Click({
    $i = $script:ComboLanguage.SelectedIndex
    if ($i -lt 0 -or $i -ge $script:Languages.Count) { return }
    $port = [int]$script:Languages[$i].LocalPort
    $url = 'http://127.0.0.1:' + $port + '/project'
    Clear-BrowserGrant
    if ($script:BrowserSid) {
        try {
            $script:BrowserGrant = [AyakaBrowserGrant]::new($port, $script:BrowserSid)
            $url = $script:BrowserGrant.Url
        } catch { Write-Log '自动登录跳转不可用，请在浏览器中登录。' }
    }
    try { Start-Process $url; Write-Log '已在默认浏览器打开协作项目页' }
    catch { Clear-BrowserGrant; Write-Log '打开浏览器失败，请检查默认浏览器设置。' }
})
$cardStatus.Controls.Add($script:BtnOpen)

$cardPair = New-UiCard 12 212 616 158 '协作账号'
$form.Controls.Add($cardPair)
$script:LabPairInfo = New-UiLabel $cardPair '' 16 40 584 40
$null = New-UiLabel $cardPair '邮箱' 16 85 46 24
$null = New-UiLabel $cardPair '密码' 16 123 46 24
$script:LabPairEmail = New-UiLabel $cardPair '' 66 85 450 24
$script:LabPairPassword = New-UiLabel $cardPair '' 66 123 368 24
foreach ($value in @($script:LabPairEmail, $script:LabPairPassword)) {
    $value.Font = New-Object System.Drawing.Font('Consolas', 10)
    $value.ForeColor = $script:UiText
}
function Hide-PairPassword {
    $script:LabPairPassword.Text = if ($script:CollabPassword) { '••••••••••••' } else { '' }
    $btnReveal.Text = '显示'
}
$btnReveal = New-UiButton '显示' 448 116 72 30 $false
$btnReveal.Add_Click({
    if ($btnReveal.Text -eq '显示') {
        $script:LabPairPassword.Text = $script:CollabPassword
        $btnReveal.Text = '隐藏'
    } else { Hide-PairPassword }
})
$form.Add_Deactivate({ Hide-PairPassword })
$btnCopyEmail = New-UiButton '复制' 528 78 72 30 $false
$btnCopyPassword = New-UiButton '复制' 528 116 72 30 $false
$btnCopyEmail.Add_Click({
    try { [System.Windows.Forms.Clipboard]::SetText($script:CollabEmail); $btnCopyEmail.Text = '已复制' }
    catch { Write-Log '复制邮箱失败，请重试。' }
})
$btnCopyPassword.Add_Click({
    Hide-PairPassword
    try { [System.Windows.Forms.Clipboard]::SetText($script:CollabPassword); $btnCopyPassword.Text = '已复制' }
    catch { Write-Log '复制密码失败，请重试。' }
})
$cardPair.Controls.Add($btnReveal)
foreach ($button in @($btnCopyPassword,$btnCopyEmail)) {
    $button.Add_Leave({ param($s,$e) if ($s.Text -eq '已复制') { $s.Text = '复制' } })
    $cardPair.Controls.Add($button)
}
$labRetry = New-UiLabel $cardPair '显示名' 16 168 60 24
$wrapRetry = New-UiInput 80 162 354 32 'Microsoft YaHei UI' 9.5
$cardPair.Controls.Add($wrapRetry)
$script:BtnRetryPair = New-UiButton '重试配对' 448 162 152 32 $true
$script:BtnRetryPair.Add_Click({
    if ($script:State -ne 'Ready') { return }
    $newName = $wrapRetry.Tag.TextBox.Text
    if ($script:NeedRegister -and (ConvertTo-SanitizedName $newName) -ne (ConvertTo-SanitizedName $script:TxtName.Text)) {
        $script:TxtName.Text = $newName
        Reset-ToIdle
        OnJoinClick
        return
    }
    $script:TxtName.Text = $newName
    $recoverOnRetry = $script:RetryPrevious
    Reset-PairState
    $script:RetryPrevious = $recoverOnRetry
    $script:State = 'Pair'
    $script:PairStage = 'Prepare'
    $script:LabStatus.Text = '正在重试协作账号配对…'
    $script:LabStatus.ForeColor = $script:UiText
    Write-Log '重试协作账号配对'
    Sync-Ui
})
$cardPair.Controls.Add($script:BtnRetryPair)

$btnLog = New-UiButton '展开连接日志' 12 164 130 30 $false
$form.Controls.Add($btnLog)
$script:TxtLog = New-Object System.Windows.Forms.TextBox
$script:TxtLog.Multiline = $true
$script:TxtLog.ReadOnly = $true
$script:TxtLog.ScrollBars = 'Vertical'
$script:TxtLog.BorderStyle = 'None'
$script:TxtLog.Bounds = New-Object System.Drawing.Rectangle(12,202,616,132)
$script:TxtLog.Font = New-Object System.Drawing.Font('Consolas', 9)
$script:TxtLog.BackColor = [System.Drawing.Color]::White
$form.Controls.Add($script:TxtLog)
$script:LogOpen = $false
$btnLog.Add_Click({ $script:LogOpen = -not $script:LogOpen; Sync-Ui })

function Sync-Ui {
    $idle = $script:State -in @('Idle','Error')
    $connected = $script:State -in @('Pair','Ready')
    $paired = $script:State -eq 'Ready'
    $retry = $paired -and $script:PairError
    $showStatus = -not $idle -or $script:LabStatus.Text.Length -gt 0
    $key = "$script:State|$showStatus|$retry|$script:LogOpen"
    if ($script:LayoutKey -eq $key) { return }
    $script:LayoutKey = $key
    $form.SuspendLayout()
    $form.AutoScrollPosition = [System.Drawing.Point]::Empty
    $cardJoin.Visible = $idle
    $script:BtnJoin.Enabled = $idle -and !$script:InstallingUpdate -and -not [string]::IsNullOrWhiteSpace($script:TxtCode.Text)
    $form.AcceptButton = if ($idle) { $script:BtnJoin } else { $null }
    $cardStatus.Visible = $showStatus
    $cardStatus.Top = if ($idle) { 212 } else { 60 }
    $cardStatus.Height = if ($connected) { 140 } elseif ($idle) { 88 } else { 100 }
    $script:LabStatus.Height = if ($idle) { 42 } else { 24 }
    $script:LabStatus.Width = if ($idle) { 584 } else { 492 }
    $script:LabNetwork.Visible = -not $idle
    $btnDisconnect.Visible = -not $idle
    $btnDisconnect.Text = if ($connected) { '断开' } else { '取消' }
    $script:BtnOpen.Visible = $script:LabAddress.Visible = $script:ComboLanguage.Visible = $connected
    $script:BtnOpen.Enabled = $paired
    $cardPair.Visible = $paired
    $cardPair.Height = if ($retry) { 208 } else { 158 }
    $labRetry.Visible = $wrapRetry.Visible = $retry
    if ($retry -and -not $script:WasRetry) { $wrapRetry.Tag.TextBox.Text = $script:TxtName.Text }
    $script:WasRetry = $retry
    $btnCopyEmail.Enabled = [bool]$script:CollabEmail
    $btnCopyPassword.Enabled = $btnReveal.Enabled = [bool]$script:CollabPassword
    if (-not $paired) {
        Hide-PairPassword
        $btnCopyEmail.Text = $btnCopyPassword.Text = '复制'
    }
    $last = if ($paired) { $cardPair } elseif ($showStatus) { $cardStatus } else { $cardJoin }
    $btnLog.Top = $last.Bottom + 12
    $btnLog.Text = if ($script:LogOpen) { '收起连接日志' } else { '展开连接日志' }
    $script:TxtLog.Top = $btnLog.Bottom + 8
    $script:TxtLog.Visible = $script:LogOpen
    $height = if ($script:LogOpen) { $script:TxtLog.Bottom + 12 } else { $btnLog.Bottom + 12 }
    $area = [System.Windows.Forms.Screen]::FromControl($form).WorkingArea
    $h = [Math]::Min($area.Height - 50, $height)
    $w = if ($h -lt $height) { 640 + [System.Windows.Forms.SystemInformation]::VerticalScrollBarWidth } else { 640 }
    $form.AutoScroll = $h -lt $height
    $form.ClientSize = New-Object System.Drawing.Size($w, $h)
    $outline = [AyakaSurface]::Shape($form.ClientRectangle, 12)
    $form.Region = New-Object Drawing.Region($outline)
    $outline.Dispose()
    $form.Invalidate()
    if ($form.Visible -and $form.Bottom -gt $area.Bottom) { $form.Top = $area.Bottom - $form.Height }
    $form.ResumeLayout()
}
$script:TxtCode.Add_TextChanged({
    $script:BtnJoin.Enabled = !$script:InstallingUpdate -and -not [string]::IsNullOrWhiteSpace($script:TxtCode.Text)
})
Sync-Ui
$form.ResumeLayout()

# ---- 加入/断开 ----
function OnJoinClick {
    if ($script:InstallingUpdate) { return }
    if ($script:State -notin @('Idle','Error')) { return }
    Reset-PairState   # 清理上次配对状态与界面
    # 校验组件完整性
    if (-not (Test-Path -LiteralPath $script:CoreExe)) {
        $script:LabStatus.Text = '未找到 ' + $script:CoreExe + '，请确认轻量端目录完整（easytier 子文件夹须与启动器同目录）。'
        $script:LabStatus.ForeColor = [System.Drawing.Color]::Firebrick
        return
    }
    # 解析邀请码
    $digits = Find-InviteCode $script:TxtCode.Text
    if (-not $digits) {
        $script:LabStatus.Text = '邀请码无效，请检查后重新输入（形如 A/XXXX-XXXX-XXXX-XXXX）。'
        $script:LabStatus.ForeColor = [System.Drawing.Color]::Firebrick
        return
    }
    $script:InviteDigits = $digits
    Write-Log '邀请码校验通过'

    # 写入配置并启动网络组件
    $workDir = Join-Path $env:TEMP 'ayaka-collab-lite'
    if (-not (Test-Path -LiteralPath $workDir)) { New-Item -ItemType Directory -Path $workDir -Force | Out-Null }
    $script:ConfigPath = Join-Path $workDir ([Guid]::NewGuid().ToString('N') + '.toml')
    [System.IO.File]::WriteAllText($script:ConfigPath, (New-GuestToml), (New-Object System.Text.UTF8Encoding($false)))
    $script:RpcPort = Get-FreePort

    $psi = New-Object System.Diagnostics.ProcessStartInfo
    $psi.FileName = $script:CoreExe
    $psi.Arguments = ('-c "{0}" -r 127.0.0.1:{1} --multi-thread' -f $script:ConfigPath, $script:RpcPort)
    $psi.WorkingDirectory = Split-Path -Parent $script:CoreExe
    $psi.UseShellExecute = $false
    $psi.CreateNoWindow = $true
    try {
        $script:CoreProcess = New-Object System.Diagnostics.Process
        $script:CoreProcess.StartInfo = $psi
        [void]$script:CoreProcess.Start()
    } catch {
        Set-Failed ('网络组件启动失败：' + $_.Exception.Message)
        return
    }
    $script:State = 'WaitCore'
    $script:Tick = 0
    $script:LabStatus.Text = '正在启动虚拟网络…'
    $script:LabStatus.ForeColor = [System.Drawing.SystemColors]::ControlText
    $script:LabNetwork.Text = ''
    $script:LabAddress.Text = ''
    $script:ComboLanguage.ClearLanguages()
    $script:BtnOpen.Enabled = $false
    Write-Log ('已启动网络组件（RPC 127.0.0.1:' + $script:RpcPort + '）')
}

# 关窗时停止网络组件（否则 easytier-core 会成为孤儿进程继续运行）
$form.Add_FormClosing({
    Clear-BrowserGrant
    try { Stop-Network -Quiet } catch { }
})

# ---- 主循环 ----
$timer = New-Object System.Windows.Forms.Timer
$timer.Interval = 500
$timer.Add_Tick({ Update-StateMachine; Receive-LiteUpdate; Sync-Ui })
$timer.Start()

Write-Log ('Ayaka 协作轻量端 v' + $script:Version + ' 已启动')
if (Test-Path -LiteralPath $script:CoreExe) {
    Write-Log ('网络组件就绪：' + $script:CoreExe)
} else {
    Write-Log ('警告：未找到网络组件 ' + $script:CoreExe + '，请确认轻量端目录完整')
}

Start-LiteUpdate
[void]$form.ShowDialog()
$timer.Stop()
Stop-Network -Quiet
