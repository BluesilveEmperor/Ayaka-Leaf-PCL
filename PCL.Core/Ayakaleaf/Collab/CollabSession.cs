using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Collections.Concurrent;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.Logging;
using PCL.Core.Users;

namespace PCL.Core.Ayakaleaf.Collab;

/// <summary>协作角色。</summary>
public enum CollabRole
{
    /// <summary>未参与协作。</summary>
    None,

    /// <summary>房主：本机服务对队友开放。</summary>
    Host,

    /// <summary>队友：接入房主的协作网络。</summary>
    Guest,
}

/// <summary>协作会话阶段。</summary>
public enum CollabStage
{
    /// <summary>空闲。</summary>
    Idle,

    /// <summary>正在开启/加入（StatusText 描述当前步骤）。</summary>
    Working,

    /// <summary>就绪：协作进行中。</summary>
    Ready,

    /// <summary>失败（StatusText 为原因）。</summary>
    Failed,
}

/// <summary>
/// 队友视角的协作账号配对子状态（独立于 <see cref="CollabStage"/>）：
/// 配对（自动开户 + 登录）在转发就绪（Ready）之后执行，配对失败不影响转发可用（D4），
/// 可经 <see cref="CollabSession.RetryPairingAsync"/> 重试。
/// </summary>
public enum CollabPairingState
{
    /// <summary>未配对（未加入或已停止）。</summary>
    NotPaired,

    /// <summary>正在配对（PairingStatusText 描述当前步骤）。</summary>
    Pairing,

    /// <summary>配对成功（GuestAccount / GuestSessionId 可用）。</summary>
    Paired,

    /// <summary>配对失败（PairingStatusText 为中文原因）。</summary>
    Failed,
}

/// <summary>协作相关的用户可见错误。</summary>
public sealed class CollabException(string message) : Exception(message);

/// <summary>一条本地端口转发：本机 LocalPort → 房主 RemotePort。</summary>
public sealed record CollabPortForward(int LocalPort, int RemotePort);

/// <summary>访客工作台可用的界面语言（按转发端口探测）。</summary>
public sealed record CollabGuestLanguage(string Code, string Name, int LocalPort);

/// <summary>协作网络中的成员。</summary>
public sealed record CollabMemberInfo(string Hostname, string IPv4, bool IsDirect, double? LatencyMs, string Tunnel)
{
    public string? GuestEmail { get; init; }
}

/// <summary>
/// 远程协作会话（单实例）：房主开放本机 Overleaf 服务、队友经虚拟网络接入。
/// 发现协议（零信令服务）：
/// 房主 hostname 编码本机端口结构 <c>ayaka-host-&lt;主端口&gt;-&lt;语言数&gt;</c>，
/// 队友 hostname 携带协作邮箱的本地部分，旧版仅有随机标识，
/// 队友扫描 peer 列表找到房主并解码端口表，逐端口建立本地转发（本地沿用同端口号，冲突时自动改用空闲端口）。
/// </summary>
public sealed partial class CollabSession : IDisposable
{
    /// <summary>房主 hostname 前缀（后接 主端口-语言数）。</summary>
    public const string HostPrefix = "ayaka-host-";

    // EasyTier 最多保留 32 个字符。长名称先传实例标识，再由房主查询完整邮箱。
    private static string GuestHostname(string email)
    {
        var local = email.Split('@')[0];
        if (!Regex.IsMatch(email, @"\A[a-z0-9._-]{1,32}\.[0-9a-f]{4}@collab\.ayaka\.local\z"))
            return "ayaka-guest-" + Guid.NewGuid().ToString("N")[..8];
        return local.Length <= 28 ? "ag1-" + local : $"ag2-{local[^4..]}-{local[..23]}";
    }

    private const int HostFindTimeoutSeconds = 30;
    private const int NodeConnectTimeoutSeconds = 10;

    // 探测仅访问本机转发的登录页，不能把上一位房主的 localhost Cookie 带给下一位。
    private static readonly HttpClient ProbeClient = new(new HttpClientHandler
    {
        UseCookies = false,
        UseProxy = false,
        AllowAutoRedirect = false,
    }) { Timeout = TimeSpan.FromSeconds(3) };

    private readonly SynchronizationContext? _uiContext = SynchronizationContext.Current;

    /// <summary>用户确认换码前后的房主相同。参数为邮箱和旧邀请码前四位。</summary>
    public Func<string, string, bool>? ConfirmPreviousHost { get; set; }

    private EasyTierInstance? _instance;
    private readonly object _lifecycle = new();
    private CancellationTokenSource? _operationCts;
    private TaskCompletionSource? _operationDone;
    private readonly SemaphoreSlim _renewGate = new(1, 1);
    private CancellationTokenSource? _monitorCts;
    private CancellationTokenSource? _pairCts;
    private string? _pairDisplayName;
    private int _disposed;

    /// <summary>会话状态变化（回调已封送到创建会话的 UI 线程）。</summary>
    public event Action? Changed;

    /// <summary>当前角色。</summary>
    public CollabRole Role { get; private set; } = CollabRole.None;

    /// <summary>当前阶段。</summary>
    public CollabStage Stage { get; private set; } = CollabStage.Idle;

    /// <summary>当前状态描述（步骤进度或失败原因）。</summary>
    public string StatusText { get; private set; } = "";

    /// <summary>邀请码（房主生成 / 队友加入后回填，规范形式 A/XXXX-XXXX-XXXX-XXXX）。</summary>
    public string? InviteCode { get; private set; }

    /// <summary>队友视角：已建立的端口转发列表。</summary>
    public IReadOnlyList<CollabPortForward> Forwards { get; private set; } = [];

    /// <summary>队友视角：访客工作台可用的界面语言。</summary>
    public IReadOnlyList<CollabGuestLanguage> GuestLanguages { get; private set; } = [];

    /// <summary>网络中的其他成员（不含本机）。</summary>
    public IReadOnlyList<CollabMemberInfo> Members { get; private set; } = [];
    // 登录事件不等同于在线状态，不用于授权，也不按 IP 猜测旧版客户端的归属。
    private ConcurrentDictionary<string, byte> _guestLogins = new();
    public IEnumerable<string> GuestLogins => _guestLogins.Keys.Order(StringComparer.Ordinal);
    public bool PackageHostReady { get; private set; }
    public static string PackageLogPath => CollabPackageHost.LogPath;
    private long _lastMemberRefresh;

    /// <summary>已连接的公共节点数（-1 未知）。</summary>
    public int ConnectedNodes { get; private set; } = -1;

    /// <summary>队友视角：房主成员信息（未发现为 null）。</summary>
    public CollabMemberInfo? HostMember => Role == CollabRole.Guest
        ? Members.FirstOrDefault(m => m.Hostname.StartsWith(HostPrefix, StringComparison.Ordinal))
        : null;

    /// <summary>队友视角：主端口（en/English）对应的本地转发端口。</summary>
    public int? MainLocalPort => Forwards.Count > 0 ? Forwards[0].LocalPort : null;

    /// <summary>队友视角：访客工作台入口地址。</summary>
    public string? GuestBaseUrl => MainLocalPort is int port ? $"http://localhost:{port}" : null;

    /// <summary>队友视角：协作账号配对状态（独立于 Stage，配对失败不影响转发可用）。</summary>
    public CollabPairingState PairingState { get; private set; } = CollabPairingState.NotPaired;

    /// <summary>队友视角：配对进度或失败原因（中文，不含任何密码信息）。</summary>
    public string PairingStatusText { get; private set; } = "";

    /// <summary>队友视角：配对成功的协作账号（密码仅存在于内存，绝不写日志）。</summary>
    public AyakaleafAccount? GuestAccount { get; private set; }

    /// <summary>队友视角：协作账号登录取得的 overleaf.sid。</summary>
    public string? GuestSessionId { get; private set; }

    /// <summary>
    /// 房主：开启协作（校验服务运行 → 下载组件 → 生成邀请码 → 启动虚拟网络）。
    /// </summary>
    public async Task StartHostAsync(CancellationToken cancellation)
    {
        var operationCts = BeginOperation();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, operationCts.Token);
        var ct = linked.Token;

        Role = CollabRole.Host;
        Stage = CollabStage.Working;
        SetStatus("正在检查服务状态…");
        RaiseChanged();
        try
        {
            if (!await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer).ConfigureAwait(false))
                throw new CollabException("Ayakaleaf 服务未运行，请先在「服务」页启动服务");

            ct.ThrowIfCancellationRequested();
            // 升级后直接开启协作时，正在运行的容器也要加载新版浏览器下载脚本。
            await AyakaleafBrowserLoginService.EnsureBrowserFeaturesAsync().ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            var languages = AyakaleafService.GetEnabledLanguages();
            int mainPort = Config.Ayakaleaf.Port;
            int portCount = languages.Count;
            if (mainPort is < 1 or > 65535 || portCount is < 1 or > 18 || mainPort + portCount - 1 > 65535)
                throw new CollabException("服务端口范围无效，请降低主端口或减少语言数量");

            SetStatus("正在准备协作组件…");
            RaiseChanged();
            await EasyTierPackage.InstallAsync(null, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            var code = CollabCode.Create();
            InviteCode = code;

            SetStatus("正在启动虚拟网络…");
            RaiseChanged();
            var instance = EasyTierInstance.Start(new EasyTierConfig
            {
                Hostname = $"{HostPrefix}{mainPort}-{portCount}",
                NetworkName = CollabCode.ToNetworkName(code),
                NetworkSecret = CollabCode.ToNetworkSecret(code),
                TcpWhitelist = Enumerable.Range(0, portCount)
                    .Select(i => (mainPort + i).ToString(CultureInfo.InvariantCulture)).ToList(),
                UdpWhitelist = [],
                Peers = CollabNodes.Effective(Config.Ayakaleaf.CollabCustomNodes),
                HideIp = Config.Ayakaleaf.CollabHideIp,
                DirectOnly = Config.Ayakaleaf.CollabDirectOnly,
            });
            instance.Exited += OnInstanceExited;
            _instance = instance;

            SetStatus("正在连接公共节点…");
            RaiseChanged();
            bool connected = false;
            for (int i = 0; i < NodeConnectTimeoutSeconds; i++)
            {
                await Task.Delay(1000, ct).ConfigureAwait(false);
                ThrowIfInstanceDead();
                int nodes = await instance.CountConnectedNodesAsync(ct).ConfigureAwait(false);
                if (nodes > 0)
                {
                    ConnectedNodes = nodes;
                    connected = true;
                    break;
                }
            }
            if (!connected)
                throw new CollabException("无法连接任何公共节点，请检查网络或在高级设置中配置自定义节点");

            ct.ThrowIfCancellationRequested();
            ThrowIfInstanceDead();
            Stage = CollabStage.Ready;
            SetStatus("协作已开启，等待队友加入…");
            StartMonitorLoop();
            RaiseChanged();
        }
        catch (OperationCanceledException)
        {
            HandleCancelled();
        }
        catch (Exception ex)
        {
            HandleFailure(ex);
        }
        finally
        {
            EndOperation(operationCts);
        }
    }

    /// <summary>
    /// 队友：加入协作（解析邀请码 → 下载组件 → 启动虚拟网络 → 寻找房主 → 逐端口转发 →
    /// Ready 后自动配对协作账号：查凭据 → 无则开户 → 登录；配对失败不影响转发可用）。
    /// </summary>
    /// <param name="inviteCode">邀请码（任意包含邀请码的文本均可）。</param>
    /// <param name="displayName">队友显示名（用于生成协作账号，自动清洗）。</param>
    public async Task JoinAsync(string inviteCode, string displayName, CancellationToken cancellation)
    {
        var operationCts = BeginOperation();
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellation, operationCts.Token);
        var ct = linked.Token;

        Role = CollabRole.Guest;
        Stage = CollabStage.Working;
        SetStatus("正在解析邀请码…");
        RaiseChanged();
        try
        {
            if (!CollabCode.TryParse(inviteCode, out var code))
                throw new CollabException("邀请码无效，请检查后重新输入");
            InviteCode = code;

            SetStatus("正在准备协作组件…");
            RaiseChanged();
            await EasyTierPackage.InstallAsync(null, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();

            SetStatus("正在启动虚拟网络…");
            RaiseChanged();
            var instance = EasyTierInstance.Start(new EasyTierConfig
            {
                Hostname = GuestHostname(CollabGuestAccountStore.TryLoadCredential(code)?.Email
                    ?? CollabGuestAccountStore.BuildCollabEmail(displayName)),
                NetworkName = CollabCode.ToNetworkName(code),
                NetworkSecret = CollabCode.ToNetworkSecret(code),
                TcpWhitelist = ["0"],
                UdpWhitelist = [],
                Peers = CollabNodes.Effective(Config.Ayakaleaf.CollabCustomNodes),
                HideIp = Config.Ayakaleaf.CollabHideIp,
                DirectOnly = Config.Ayakaleaf.CollabDirectOnly,
            });
            instance.Exited += OnInstanceExited;
            _instance = instance;

            SetStatus("正在寻找房主…");
            RaiseChanged();
            EasyTierPeer? host = null;
            for (int i = 0; i < HostFindTimeoutSeconds; i++)
            {
                await Task.Delay(1000, ct).ConfigureAwait(false);
                ThrowIfInstanceDead();
                var peers = await instance.GetPeersAsync(ct).ConfigureAwait(false);
                host = peers.FirstOrDefault(p =>
                    p.IsMember && p.Hostname.StartsWith(HostPrefix, StringComparison.Ordinal));
                if (host is not null) break;
            }
            if (host is null || string.IsNullOrEmpty(host.IPv4))
                throw new CollabException("未能找到房主，请确认邀请码正确且房主已开启协作");

            // 解码房主端口结构：ayaka-host-<主端口>-<语言数>
            var parts = host.Hostname[HostPrefix.Length..].Split('-');
            if (parts.Length != 2
                || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out int mainPort)
                || !int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out int portCount)
                || mainPort is <= 0 or > 65535
                || portCount is <= 0 or > 18 || mainPort + portCount - 1 > 65535)
            {
                throw new CollabException("房主端口信息解析失败：" + host.Hostname);
            }

            SetStatus("正在建立端口转发…");
            RaiseChanged();
            var hostAddress = IPAddress.Parse(host.IPv4);
            var forwards = new List<CollabPortForward>();
            for (int i = 0; i < portCount; i++)
            {
                int remotePort = mainPort + i;
                // 本地沿用同端口号（浏览器地址与房主一致）；被占用时改用空闲端口
                int localPort = IsLocalPortFree(remotePort) ? remotePort : EasyTierInstance.FindFreePort();
                var bind = new IPEndPoint(IPAddress.Loopback, localPort);
                var target = new IPEndPoint(hostAddress, remotePort);
                if (!await instance.AddPortForwardAsync("tcp", bind, target, ct).ConfigureAwait(false))
                    throw new CollabException($"端口转发建立失败（远程端口 {remotePort}），请重试");
                ct.ThrowIfCancellationRequested();
                forwards.Add(new CollabPortForward(localPort, remotePort));
            }
            Forwards = forwards;

            SetStatus("正在探测服务语言…");
            RaiseChanged();
            await ProbeGuestLanguagesAsync(ct).ConfigureAwait(false);

            ct.ThrowIfCancellationRequested();
            ThrowIfInstanceDead();
            Stage = CollabStage.Ready;
            SetStatus("已加入协作");
            StartMonitorLoop();
            StartPairing(displayName); // 自动配对协作账号（失败不改变 Ready，可重试）
            RaiseChanged();
        }
        catch (OperationCanceledException)
        {
            HandleCancelled();
        }
        catch (Exception ex)
        {
            HandleFailure(ex);
        }
        finally
        {
            EndOperation(operationCts);
        }
    }

    /// <summary>停止协作会话（可随时调用）。</summary>
    public Task StopAsync()
    {
        lock (_lifecycle)
        {
            if (_operationDone is { } done)
            {
                _operationCts?.Cancel();
                return done.Task;
            }
            HandleCancelled();
            return Task.CompletedTask;
        }
    }

    private CancellationTokenSource BeginOperation()
    {
        lock (_lifecycle)
        {
            ObjectDisposedException.ThrowIf(_disposed != 0, this);
            EnsureStartable();
            if (_operationDone != null) throw new InvalidOperationException("请等待上一协作操作结束");
            _operationDone = new(TaskCreationOptions.RunContinuationsAsynchronously);
            return _operationCts = new CancellationTokenSource();
        }
    }

    private void EndOperation(CancellationTokenSource operation)
    {
        lock (_lifecycle)
        {
            if (operation.IsCancellationRequested && Stage != CollabStage.Idle) HandleCancelled();
            _operationCts = null;
            operation.Dispose();
            _operationDone!.TrySetResult();
            _operationDone = null;
        }
    }

    /// <summary>
    /// 队友视角：重试协作账号配对（配对失败后调用；转发保持可用，不重新加入网络）。
    /// </summary>
    /// <exception cref="InvalidOperationException">当前不在「已加入且配对失败」的状态。</exception>
    public Task RetryPairingAsync()
    {
        if (Role != CollabRole.Guest || Stage != CollabStage.Ready)
            throw new InvalidOperationException("当前没有可重试配对的协作会话");
        if (PairingState == CollabPairingState.Pairing)
            throw new InvalidOperationException("正在配对中，请稍候");

        StartPairing(_pairDisplayName ?? "");
        return Task.CompletedTask;
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) != 0) return;
        lock (_lifecycle)
        {
            _operationCts?.Cancel();
            HandleCancelled();
        }
    }

    // ---------------- 协作账号配对（Ready 之后的独立子状态，失败不影响转发） ----------------

    /// <summary>启动（或重启）配对：独立取消源驱动，网络加入流程的令牌不影响配对生命周期。</summary>
    private void StartPairing(string displayName)
    {
        _pairDisplayName = displayName;
        _pairCts?.Cancel();
        _pairCts?.Dispose();
        var cts = new CancellationTokenSource();
        _pairCts = cts;
        _ = RunPairingAsync(displayName, cts.Token);
    }

    /// <summary>
    /// 配对核心：查本机该邀请码的既有凭据 → 有则直接登录（不开户）；无则按
    /// 「协作邮箱 + 随机密码」注册 → 登录 → 保存凭据（DPAPI 加密，按邀请码隔离）。
    /// 任一步失败：PairingState=Failed + 中文原因，会话保持 Ready（转发可用，可重试）。
    /// </summary>
    private async Task RunPairingAsync(string displayName, CancellationToken ct)
    {
        var baseUrl = GuestBaseUrl;
        var code = InviteCode;
        if (string.IsNullOrEmpty(baseUrl) || string.IsNullOrEmpty(code))
            return; // 转发未就绪（极小概率竞态）：保持 NotPaired，由界面按未配对展示

        PairingState = CollabPairingState.Pairing;

        // 1) 查既有凭据：同一实例对同一邀请码重复加入直接登录，绝不重复开户（FR-006）
        var credential = CollabGuestAccountStore.TryLoadCredential(code);
        bool retry = _retryWithPrevious;
        _retryWithPrevious = false;
        PairingStatusText = "正在检查协作账号…";
        RaiseChanged();

        try
        {
            var email = credential?.Email ?? CollabGuestAccountStore.BuildCollabEmail(displayName);
            var previous = credential is null || retry
                ? CollabGuestAccountStore.SelectPrevious(email, credential?.Password, ConfirmPreviousHost, ct)
                : null;
            ct.ThrowIfCancellationRequested();
            var account = previous ?? credential ?? new AyakaleafAccount(email, CollabGuestAccountStore.GenerateCollabPassword());
            bool register = previous is null && credential is null;
            PairingStatusText = register ? "正在自动创建协作账号…" : "正在登录协作账号…";
            RaiseChanged();

            using var client = new CollabAccountClient(baseUrl);
            if (register)
            {
                // 3) 注册：命中「已存在」（凭据丢失重装场景）抛 AccountConflict，
                //    Message 含「联系房主重置密码 / 改显示名重新开户」的可操作建议
                await client.RegisterAsync(account, ct).ConfigureAwait(false);

                // 注册成功立即落盘凭据（DPAPI 加密，按邀请码隔离）：
                // 即使随后登录失败（网络抖动），重试配对也只登录不开户，绝不产生重复账号
                CollabGuestAccountStore.SaveCredential(code, account);
            }

            // 4) 登录：失败按「已被房主停用 / 密码不符」区分中文文案
            var sid = await client.LoginAsync(account, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (previous is not null) CollabGuestAccountStore.SaveCredential(code, account);

            lock (_lifecycle)
            {
                ct.ThrowIfCancellationRequested();
                GuestAccount = account;
                GuestSessionId = sid;
                PairingState = CollabPairingState.Paired;
                PairingStatusText = "协作账号已就绪";
            }
            LogWrapper.Info($"[Collab] 协作账号配对完成：{account.Email}");
        }
        catch (OperationCanceledException)
        {
            // 配对被主动取消（停止协作 / 重新配对）：状态由后续流程重置，不视为失败
        }
        catch (Exception ex)
        {
            lock (_lifecycle)
            {
                if (ct.IsCancellationRequested) return;
                PairingState = CollabPairingState.Failed;
                _retryWithPrevious = ex is AyakaleafAccountException { Kind: AyakaleafAccountErrorKind.CredentialInvalid };
                PairingStatusText = ex is AyakaleafAccountException ? ex.Message : "自动配对出错：" + ex.Message;
            }
            LogWrapper.Warn(ex, "Collab", "协作账号配对失败（转发保持可用）");
        }

        RaiseChanged();
    }

    /// <summary>只为当前配对续期，同一批工作台共享一次重新登录。</summary>
    public async Task<string?> RenewGuestSessionAsync(IReadOnlyList<CollabGuestLanguage> languages, string expiredSid)
    {
        await _renewGate.WaitAsync().ConfigureAwait(false);
        try
        {
            AyakaleafAccount account;
            string url;
            CancellationToken ct;
            lock (_lifecycle)
            {
                if (Stage != CollabStage.Ready || Role != CollabRole.Guest || _pairCts == null ||
                    !ReferenceEquals(GuestLanguages, languages) || GuestBaseUrl == null || GuestAccount == null)
                    return null;
                if (GuestSessionId != expiredSid) return GuestSessionId;
                account = GuestAccount;
                url = GuestBaseUrl;
                ct = _pairCts.Token;
            }
            using var client = new CollabAccountClient(url);
            var sid = await client.LoginAsync(account, ct).ConfigureAwait(false);
            lock (_lifecycle)
            {
                if (ct.IsCancellationRequested || !ReferenceEquals(GuestLanguages, languages)) return null;
                return GuestSessionId = sid;
            }
        }
        catch (OperationCanceledException) when (!ReferenceEquals(GuestLanguages, languages)) { return null; }
        finally { _renewGate.Release(); }
    }

    private bool _retryWithPrevious;

    /// <summary>复位配对子状态（停止会话 / 重新加入时调用）。</summary>
    private void ResetPairingState()
    {
        _retryWithPrevious = false;
        _pairCts?.Cancel();
        _pairCts?.Dispose();
        _pairCts = null;
        _pairDisplayName = null;
        PairingState = CollabPairingState.NotPaired;
        PairingStatusText = "";
        GuestAccount = null;
        GuestSessionId = null;
    }

    // ---------------- 内部实现 ----------------

    private void EnsureStartable()
    {
        if (Stage == CollabStage.Working) throw new InvalidOperationException("已有协作操作正在进行中");
        if (Stage == CollabStage.Ready) throw new InvalidOperationException("协作已在进行中，请先停止当前会话");
    }

    private void ThrowIfInstanceDead()
    {
        if (_instance is null || !_instance.IsAlive)
            throw new CollabException("网络组件已退出，请重试");
    }

    private void HandleCancelled()
    {
        StopInternal();
        Role = CollabRole.None;
        Stage = CollabStage.Idle;
        InviteCode = null;
        ResetPairingState();
        SetStatus("");
        RaiseChanged();
    }

    private void HandleFailure(Exception ex)
    {
        ResetPairingState();
        StopInternal();
        Role = CollabRole.None;
        InviteCode = null;
        Stage = CollabStage.Failed;
        SetStatus(ex is CollabException ? ex.Message : "发生错误：" + ex.Message);
        LogWrapper.Error(ex, "Collab", "协作会话失败");
        RaiseChanged();
    }

    private void StopInternal()
    {
        _monitorCts?.Cancel();
        _monitorCts?.Dispose();
        _monitorCts = null;
        if (_instance is not null)
        {
            _instance.Exited -= OnInstanceExited;
            _instance.Dispose();
            _instance = null;
        }
        Members = [];
        _guestLogins = new();
        PackageHostReady = false;
        Interlocked.Exchange(ref _lastMemberRefresh, 0);
        ConnectedNodes = -1;
        Forwards = [];
        GuestLanguages = [];
    }

    private void OnInstanceExited(object? sender, EventArgs e)
    {
        lock (_lifecycle)
        {
            if (Stage != CollabStage.Ready || !ReferenceEquals(sender, _instance)) return;
            HandleFailure(new CollabException("网络组件意外退出，协作已中断"));
        }
    }

    private void StartMonitorLoop()
    {
        var cts = new CancellationTokenSource();
        _monitorCts = cts;
        var token = cts.Token;
        _ = Task.Run(() => MonitorLoopAsync(token));
        if (Role == CollabRole.Host)
        {
            var user = LocalUserSession.Instance.Current?.UserName;
            var logins = _guestLogins;
            _ = Task.Run(async () =>
            {
                // 快速重新开启时旧进程可能仍占用套接字；服务重启也会断开通知通道。
                int seconds = 1;
                while (!token.IsCancellationRequested && LocalUserSession.Instance.Current?.UserName == user)
                {
                    await RunPackagesAsync(user ?? "", logins, token).ConfigureAwait(false);
                    if (token.IsCancellationRequested) break;
                    try { await Task.Delay(TimeSpan.FromSeconds(seconds), token).ConfigureAwait(false); }
                    catch (OperationCanceledException) { break; }
                    seconds = Math.Min(30, seconds * 2);
                }
            });
        }
    }

    private async Task RunPackagesAsync(string user, ConcurrentDictionary<string, byte> logins, CancellationToken ct)
    {
        try
        {
            var email = AyakaleafAccountService.LocalAccountEmail(user);
            bool Online(string guest) =>
                !ct.IsCancellationRequested && Stage == CollabStage.Ready && Role == CollabRole.Host &&
                _instance?.IsAlive == true && LocalUserSession.Instance.Current?.UserName == user &&
                Environment.TickCount64 - Interlocked.Read(ref _lastMemberRefresh) < 15000 &&
                Members.Any(m => string.Equals(m.GuestEmail, guest, StringComparison.OrdinalIgnoreCase));
            void OnLogin(string address)
            {
                if (!ct.IsCancellationRequested && LocalUserSession.Instance.Current?.UserName == user &&
                    logins.TryAdd(address, 0)) RaiseChanged();
            }
            await new CollabPackageHost(email, Online, OnLogin).RunAsync(ready =>
            {
                lock (_lifecycle)
                {
                    if (ct.IsCancellationRequested || !ReferenceEquals(logins, _guestLogins)) return;
                    PackageHostReady = ready;
                }
                RaiseChanged();
            }, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            LogWrapper.Warn(ex, "Collab", "协作邮箱与宏包管理通道未就绪，将自动重连");
        }
        catch (Exception) when (ct.IsCancellationRequested) { }
    }

    private async Task MonitorLoopAsync(CancellationToken ct)
    {
        var resolved = new ConcurrentDictionary<string, string>();
        var nextLookup = new Dictionary<string, DateTime>();
        var observed = new HashSet<string>();
        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(2));
        while (!ct.IsCancellationRequested)
        {
            try
            {
                if (!await timer.WaitForNextTickAsync(ct).ConfigureAwait(false)) break;
                var instance = _instance;
                if (instance is null) return;
                if (!instance.IsAlive)
                {
                    OnInstanceExited(instance, EventArgs.Empty);
                    return;
                }

                int nodes = await instance.CountConnectedNodesAsync(ct).ConfigureAwait(false);
                var peers = await instance.GetPeersAsync(ct).ConfigureAwait(false);
                ct.ThrowIfCancellationRequested();
                var members = peers
                    .Where(p => p.IsMember && !p.IsLocal)
                    .Select(p => new CollabMemberInfo(p.Hostname, p.IPv4, p.IsDirect, p.LatencyMs, p.Tunnel))
                    .ToList();
                if (Role == CollabRole.Host)
                {
                    // 首轮查询可能早于开户。登录通知到达后立即重查长名称，避免等到下一次轮询。
                    foreach (var address in _guestLogins.Keys)
                        if (observed.Add(address)) nextLookup.Remove(GuestHostname(address));
                    for (int i = 0; i < members.Count; i++)
                    {
                        var host = members[i].Hostname;
                        if (Regex.IsMatch(host, @"\Aag1-[a-z0-9._-]{1,23}\.[0-9a-f]{4}\z"))
                            resolved[host] = host[4..] + "@" + CollabGuestAccountStore.CollabEmailDomain;
                        else if (Regex.IsMatch(host, @"\Aag2-[0-9a-f]{4}-[a-z0-9._-]{23}\z")
                            && !resolved.ContainsKey(host) && DateTime.UtcNow >= nextLookup.GetValueOrDefault(host))
                        {
                            nextLookup[host] = DateTime.UtcNow.AddMinutes(1);
                            _ = ResolveGuestAsync(host, resolved, ct);
                        }
                        members[i] = members[i] with { GuestEmail = resolved.GetValueOrDefault(host) };
                    }
                }
                lock (_lifecycle)
                {
                    ct.ThrowIfCancellationRequested();
                    ConnectedNodes = nodes;
                    Members = members;
                    Interlocked.Exchange(ref _lastMemberRefresh, Environment.TickCount64);
                }
                RaiseChanged();
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                LogWrapper.Warn(ex, "Collab", "协作状态刷新失败，将在下一轮重试");
            }
        }
    }

    /// <summary>按转发端口探测房主的界面语言（读取 /login 页面的 lang 属性；主端口固定 en）。</summary>
    private async Task ProbeGuestLanguagesAsync(CancellationToken cancellation)
    {
        var forwards = Forwards;
        if (forwards.Count == 0) return;

        var probes = new List<Task<CollabGuestLanguage?>>(forwards.Count);
        for (int i = 0; i < forwards.Count; i++)
        {
            probes.Add(ProbeLanguageAsync(forwards[i], i, cancellation));
        }
        var results = await Task.WhenAll(probes).ConfigureAwait(false);
        cancellation.ThrowIfCancellationRequested();
        GuestLanguages = results.OfType<CollabGuestLanguage>().ToList();
    }

    private static async Task<CollabGuestLanguage?> ProbeLanguageAsync(CollabPortForward forward, int index, CancellationToken cancellation)
    {
        // 主端口固定绑定 en/English
        if (index == 0)
            return new CollabGuestLanguage("en", "English", forward.LocalPort);

        try
        {
            using var response = await ProbeClient.GetAsync($"http://localhost:{forward.LocalPort}/login", cancellation).ConfigureAwait(false);
            string html = await response.Content.ReadAsStringAsync(cancellation).ConfigureAwait(false);
            var match = HtmlLangRegex().Match(html);
            if (!match.Success) return null;

            string code = match.Groups[1].Value;
            var supported = AyakaleafService.SupportedLanguages.FirstOrDefault(l =>
                string.Equals(l.Code, code, StringComparison.OrdinalIgnoreCase));
            return new CollabGuestLanguage(supported?.Code ?? code, supported?.NativeName ?? code, forward.LocalPort);
        }
        catch
        {
            // 探测失败不阻塞加入流程，该端口不出现在语言下拉中
            return null;
        }
    }

    private static bool IsLocalPortFree(int port)
    {
        try
        {
            var listener = new TcpListener(IPAddress.Loopback, port);
            listener.Start();
            listener.Stop();
            return true;
        }
        catch (SocketException)
        {
            return false;
        }
    }

    private static async Task ResolveGuestAsync(string host, ConcurrentDictionary<string, string> resolved, CancellationToken ct)
    {
        try
        {
            var suffix = "." + host[4..8] + "@" + CollabGuestAccountStore.CollabEmailDomain;
            var accounts = await AyakaleafAccountService.ListServerAccountsAsync(suffix, ct).ConfigureAwait(false);
            var matches = accounts.Select(a => a.Email)
                .Where(email => email.StartsWith(host[9..], StringComparison.Ordinal)
                    && email.EndsWith(suffix, StringComparison.Ordinal))
                .Distinct().ToArray();
            if (matches.Length == 1)
                resolved[host] = matches[0];
        }
        catch (OperationCanceledException) { }
        catch (Exception ex) { LogWrapper.Warn(ex, "Collab", "查询协作邮箱失败"); }
    }

    private void SetStatus(string text) => StatusText = text;

    private void RaiseChanged()
    {
        var handler = Changed;
        if (handler is null) return;
        if (_uiContext is not null) _uiContext.Post(_ => handler(), null);
        else Task.Run(handler);
    }

    [GeneratedRegex(@"<html[^>]*\blang\s*=\s*""([a-zA-Z\-]+)""")]
    private static partial Regex HtmlLangRegex();
}

/// <summary>
/// 全局协作会话服务：进程内单例，切页保持会话存活，退出时统一释放。
/// </summary>
public static class CollabService
{
    /// <summary>当前协作会话（未创建为 null）。</summary>
    public static CollabSession? Session { get; private set; }

    /// <summary>获取或创建全局协作会话。</summary>
    public static CollabSession GetOrCreateSession()
    {
        Session ??= new CollabSession();
        return Session;
    }

    /// <summary>停止并释放协作会话（应用退出时调用；JobObject 保证子进程一并结束）。</summary>
    public static void Shutdown()
    {
        Session?.Dispose();
        Session = null;
    }
}
