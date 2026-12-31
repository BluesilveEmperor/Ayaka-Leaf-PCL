using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.Ayakaleaf.Agent;
using PCL.Core.Logging;
using PCL.Core.Users;

namespace PCL.Core.Ayakaleaf;

/// <summary>同步方向（plan R10：v1 固定双向）。</summary>
public enum SyncDirection
{
    /// <summary>双向同步。</summary>
    Bidirectional,
}

/// <summary>冲突策略（FR-017：v1 固定保留双方版本）。</summary>
public enum SyncConflictPolicy
{
    /// <summary>保留双方版本并显式提示。</summary>
    KeepBoth,
}

/// <summary>同步通知类别。</summary>
public enum SyncNoticeKind
{
    /// <summary>同步冲突（已按约定保留双方版本）。</summary>
    Conflict,

    /// <summary>同步出错（本轮失败，下轮自动重试）。</summary>
    Error,

    /// <summary>常规信息（如二进制文件修改不支持推送的说明）。</summary>
    Info,
}

/// <summary>
/// 本地文件夹同步绑定（US11 / plan R10 SyncBinding）。
/// 一个本地目录同一时刻至多绑定一个项目，反之亦然（<see cref="FolderSyncService"/> 绑定时校验）。
/// </summary>
public sealed class SyncBinding
{
    /// <summary>绑定标识（GUID N 格式）。</summary>
    public string BindingId { get; set; } = "";

    /// <summary>防止切换启动器账号后自动上传另一名用户的本地文件。</summary>
    public string UserName { get; set; } = "";

    /// <summary>本地目录（Windows 绝对路径）。</summary>
    public string LocalPath { get; set; } = "";

    /// <summary>Overleaf 项目标识（24 位十六进制 ObjectId）。</summary>
    public string ProjectId { get; set; } = "";

    /// <summary>项目显示名（仅用于界面展示与通知文案）。</summary>
    public string ProjectName { get; set; } = "";

    /// <summary>容器内项目目录（信息字段：当前同步经 HTTP/DB 通道，不依赖该路径）。</summary>
    public string ProjectPath { get; set; } = "";

    /// <summary>同步方向。</summary>
    public SyncDirection Direction { get; set; } = SyncDirection.Bidirectional;

    /// <summary>冲突策略。</summary>
    public SyncConflictPolicy ConflictPolicy { get; set; } = SyncConflictPolicy.KeepBoth;

    /// <summary>是否暂停（暂停期间不监听、不同步）。</summary>
    public bool Paused { get; set; }

    /// <summary>最近一次成功同步时间（UTC）。</summary>
    public DateTime LastSyncAtUtc { get; set; }
}

/// <summary>同步通知（冲突 / 错误 / 信息；UI 订阅后转中文提示）。</summary>
public sealed record SyncNotice(
    SyncNoticeKind Kind,
    string BindingId,
    string ProjectName,
    string Message);

/// <summary>一次同步周期的统计结果。</summary>
public sealed record SyncCycleStats(
    int Pulled,
    int Pushed,
    int Conflicts,
    int Errors,
    string? Error)
{
    /// <summary>空统计（跳过或无可同步内容）。</summary>
    public static readonly SyncCycleStats Empty = new(0, 0, 0, 0, null);
}

/// <summary>
/// 本地文件夹双向同步服务（US11 / FR-016 / FR-017，plan R10）。
/// <para>
/// 架构（HTTP + 容器内执行混合通道，2026-11 对镜像内服务实证）：
/// </para>
/// <para>
/// <b>拉取（容器 → 本地）</b>：会话 <c>GET /Project/:id/download/zip</c> 下载项目 zip
/// （该路由在打包前先执行 <c>DocumentUpdaterHandler.flushProjectToMongo</c>，
/// 编辑中的未落盘内容也会包含，无需手动 flush）；与本地清单
/// <c>.ayaka-sync.json</c>（记录每个文件上次同步时的 SHA256）三方比对后应用。
/// </para>
/// <para>
/// <b>推送（本地 → 容器）</b>：文本经登录会话访问项目的 ayaka-sync 接口。
/// 服务端核对成员、文档 ID 与路径，在更新锁内检查文档版本后通过 OT 提交。
/// 已连接的协作者会收到实时更新。项目目录来自只读 Mongo 查询。
/// 新增文件经会话 <c>POST /Project/:id/upload</c>（multipart 字段 <c>qqfile</c>，
/// 表单 <c>name</c>/<c>relativePath</c>，查询 <c>folder_id</c>）上传。
/// </para>
/// <para>
/// <b>冲突（FR-017）</b>：同一文件双端都改过且内容不同 → 以远端为当前版本落盘，
/// 本地修改保存为冲突副本 <c>名称.conflict-YYYYMMDD-HHMMSS.扩展名</c>，
/// 双方版本均保留且显式通知，绝不静默覆盖。
/// </para>
/// <para>
/// <b>v1 范围限制</b>：删除/重命名不主动传播（无 HTTP 删除实体的路由）；
/// 本地删除的文件远端保留、远端删除的文件本地保留；已存在二进制文件的修改
/// 不支持推送（请在工作台替换），新增二进制文件可正常上传。
/// </para>
/// </summary>
public static partial class FolderSyncService
{
    /// <summary>同步清单文件名（存于绑定目录根部，记录每文件上次同步的 SHA256）。</summary>
    private const string ManifestFileName = ".ayaka-sync.json";

    /// <summary>冲突副本命名：名称.conflict-YYYYMMDD-HHMMSS.扩展名。</summary>
    private const string ConflictInfix = ".conflict-";

    /// <summary>远端轮询间隔（秒）。</summary>
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(30);

    /// <summary>本地变更防抖窗口（FileSystemWatcher 事件聚合）。</summary>
    private static readonly TimeSpan WatcherDebounce = TimeSpan.FromSeconds(1.5);

    /// <summary>错误通知节流：同一绑定至少间隔 10 分钟才重复提示同类错误。</summary>
    private static readonly TimeSpan ErrorNoticeThrottle = TimeSpan.FromMinutes(10);

    /// <summary>项目 ObjectId 校验。</summary>
    [GeneratedRegex(@"^[0-9a-fA-F]{24}$")]
    private static partial Regex ProjectIdRegex();

    /// <summary>冲突副本匹配（含无扩展名形态）。</summary>
    [GeneratedRegex(@"\.conflict-\d{8}-\d{6}(?:-\d+)?(\.[^.]*)?$")]
    private static partial Regex ConflictCopyRegex();

    /// <summary>同步通知（冲突 / 错误 / 信息）。后台线程触发，订阅方需自行调度到 UI 线程。</summary>
    public static event Action<SyncNotice>? NoticeReceived;

    /// <summary>绑定列表（配置持久化，详见 <see cref="Config"/> 的 AyakaleafSyncBindings 项）。</summary>
    public static IReadOnlyList<SyncBinding> GetBindings() => Config.Ayakaleaf.SyncBindings
        .Where(b => string.IsNullOrEmpty(b.UserName) || b.UserName == OverleafProjectContentService.CurrentUser).ToList();

    /// <summary>按标识取绑定；不存在返回 null。</summary>
    public static SyncBinding? GetBinding(string bindingId) =>
        Config.Ayakaleaf.SyncBindings.FirstOrDefault(b => b.BindingId == bindingId);

    /// <summary>按项目标识取绑定；未绑定返回 null。</summary>
    public static SyncBinding? FindBindingByProject(string projectId) =>
        Config.Ayakaleaf.SyncBindings.FirstOrDefault(b => b.ProjectId == projectId);

    /// <summary>按本地路径取绑定（完全一致才命中）；未绑定返回 null。</summary>
    public static SyncBinding? FindBindingByLocalPath(string localPath)
    {
        var normalized = NormalizeLocalPath(localPath);
        return Config.Ayakaleaf.SyncBindings.FirstOrDefault(b =>
            string.Equals(NormalizeLocalPath(b.LocalPath), normalized, StringComparison.OrdinalIgnoreCase));
    }

    // ---------------- 运行时 ----------------

    private sealed class BindingRuntime
    {
        public required SyncBinding Binding;
        public readonly Queue<SyncActivity> Pending = new();
        public FileSystemWatcher? Watcher;
        public Timer? Debounce;
        public Timer? Poll;
        public readonly CancellationTokenSource Stopped = new();
        public readonly SemaphoreSlim CycleLock = new(1, 1);
        public DateTime LastErrorNoticeUtc = DateTime.MinValue;
        public string? LastErrorMessage;

        /// <summary>服务端限流（HTTP 429）后的退避截止时间；期间轮询直接跳过，避免持续触发限流。</summary>
        public DateTime BackoffUntilUtc = DateTime.MinValue;

        /// <summary>连续限流退避次数（渐进退避 3→6→12 分钟，任一周期成功后清零）。</summary>
        public int BackoffStreak;
    }

    private static readonly object RuntimeGate = new();
    private static readonly Dictionary<string, BindingRuntime> Runtimes = [];
    private static bool _started;

    /// <summary>配置列表读改写互斥（后台同步周期与界面操作并发更新绑定）。</summary>
    private static readonly object ConfigWriteGate = new();

    /// <summary>
    /// 启动全部已保存绑定的监听与轮询（幂等；应用启动后调用一次）。
    /// 服务栈未运行时周期自动跳过，服务就绪后自动恢复同步。
    /// </summary>
    public static void StartAll()
    {
        lock (RuntimeGate)
        {
            if (_started) return;
            _started = true;
            foreach (var binding in Config.Ayakaleaf.SyncBindings)
                StartRuntime(binding);
        }
    }

    /// <summary>停止全部监听（应用退出时调用；绑定配置保留）。</summary>
    public static void StopAll()
    {
        lock (RuntimeGate)
        {
            foreach (var runtime in Runtimes.Values)
                DisposeRuntime(runtime);
            Runtimes.Clear();
            _started = false;
        }
    }

    private static BindingRuntime StartRuntime(SyncBinding binding)
    {
        var runtime = new BindingRuntime { Binding = binding };

        // 远端轮询：容器内变更（编辑器保存）宿主无法挂监听，轮询是最可靠通道（plan R10）
        runtime.Poll = new Timer(
            _ => ScheduleCycle(runtime), null, PollInterval, PollInterval);

        // 本地监听：准实时感知本地编辑器保存
        try
        {
            var watcher = new FileSystemWatcher(binding.LocalPath)
            {
                IncludeSubdirectories = true,
                InternalBufferSize = 256 * 1024, // 大目录批量保存时降低丢事件概率
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName |
                               NotifyFilters.LastWrite | NotifyFilters.Size,
            };
            watcher.Changed += (_, e) => OnWatcherEvent(binding, runtime, e.FullPath);
            watcher.Created += (_, e) => OnWatcherEvent(binding, runtime, e.FullPath);
            watcher.Deleted += (_, e) => OnWatcherEvent(binding, runtime, e.FullPath);
            watcher.Renamed += (_, e) => OnWatcherEvent(binding, runtime, e.OldFullPath, e.FullPath);
            watcher.Error += (_, e) =>
            {
                LogWrapper.Warn($"[Ayakaleaf] 本地同步监听异常（{binding.ProjectName}）：{e.GetException().Message}");
                TriggerDebouncedCycle(runtime); // 缓冲区溢出等：立即做一次全量比对兜底
            };
            watcher.EnableRaisingEvents = true;
            runtime.Watcher = watcher;
        }
        catch (Exception ex)
        {
            // 目录被删除/不可访问等：监听不可用但轮询仍可工作（拉取不依赖本地监听）
            LogWrapper.Warn($"[Ayakaleaf] 本地同步监听启动失败（{binding.ProjectName}）：{ex.Message}");
        }

        Runtimes[binding.BindingId] = runtime;
        LogWrapper.Info($"[Ayakaleaf] 本地同步已启动：{binding.LocalPath} ↔ {binding.ProjectName}（{binding.ProjectId}）");
        return runtime;
    }

    /// <summary>
    /// watcher 事件入口：同步自身产物（清单及其临时文件、冲突副本、编译产物等）不触发同步周期。
    /// 否则每轮末尾的清单落盘会再次触发 watcher，形成「写清单→触发→下载 zip→再写清单」的
    /// 自激循环，几十秒内打爆服务端 zip 下载限流（HTTP 429），同步永久卡死。
    /// </summary>
    private static void OnWatcherEvent(SyncBinding binding, BindingRuntime runtime, params string[] fullPaths)
    {
        foreach (var fullPath in fullPaths)
        {
            if (!IsWatcherPathExcluded(binding, fullPath))
            {
                TriggerDebouncedCycle(runtime);
                return;
            }
        }
    }

    /// <summary>该 watcher 事件路径是否应忽略（清单及临时文件 / 冲突副本 / 编译产物 / 根目录本身）。</summary>
    private static bool IsWatcherPathExcluded(SyncBinding binding, string fullPath)
    {
        var root = binding.LocalPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        if (fullPath.Length <= root.Length ||
            !fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            return true;
        var relPath = NormalizeRelativePath(
            fullPath[(root.Length + 1)..].Replace(Path.DirectorySeparatorChar, '/'));
        return relPath is null || IsExcludedLocalFile(relPath);
    }

    /// <summary>本地事件防抖：聚合连续保存，静置后触发一轮同步。</summary>
    private static void TriggerDebouncedCycle(BindingRuntime runtime)
    {
        lock (runtime)
        {
            runtime.Debounce?.Dispose();
            runtime.Debounce = new Timer(
                _ => ScheduleCycle(runtime), null, WatcherDebounce, Timeout.InfiniteTimeSpan);
        }
    }

    /// <summary>调度一轮同步：已在执行则跳过（不排队，下一轮轮询自然补上）。</summary>
    private static void ScheduleCycle(BindingRuntime runtime)
    {
        _ = Task.Run(async () =>
        {
            // 服务端限流退避期：跳过本轮，避免 429 自激循环（登录与下载都被限流）
            if (runtime.BackoffUntilUtc > DateTime.UtcNow) return;
            if (!await runtime.CycleLock.WaitAsync(0).ConfigureAwait(false)) return;
            try
            {
                await RunCycleAsync(runtime, CancellationToken.None).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                // 正常取消
            }
            catch (Exception ex)
            {
                LogWrapper.Warn(ex, "[Ayakaleaf] 本地同步周期执行失败");
                RaiseError(runtime, "本地同步执行失败：" + ex.Message);
            }
            finally
            {
                FlushActivity(runtime);
                runtime.CycleLock.Release();
            }
        });
    }

    /// <summary>连续限流退避分钟数：第 1 次 3 分钟，逐次翻倍至 12 分钟封顶。</summary>
    private static int BackoffMinutes(int streak) =>
        Math.Min(3 << Math.Min(streak - 1, 2), 12);

    /// <summary>
    /// 立即执行一轮完整同步（绑定管理界面的「立即同步」按钮）。
    /// 等待进行中的周期结束后执行；暂停中的绑定执行后将恢复暂停状态。
    /// </summary>
    public static async Task<SyncCycleStats> SyncNowAsync(string bindingId, CancellationToken ct = default)
    {
        BindingRuntime? runtime;
        lock (RuntimeGate)
            Runtimes.TryGetValue(bindingId, out runtime);
        if (runtime is null)
            throw new InvalidOperationException("同步绑定不存在或已解除。");

        await runtime.CycleLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            return await RunCycleAsync(runtime, ct, manual: true).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            if (runtime.Binding.UserName == OverleafProjectContentService.CurrentUser)
                Record(runtime, "手动同步中断", "", ex.Message);
            throw;
        }
        finally
        {
            FlushActivity(runtime);
            runtime.CycleLock.Release();
        }
    }

    // ---------------- 绑定管理 ----------------

    /// <summary>
    /// 建立绑定：校验（路径存在且可写、单目录单项目、项目可达、容器执行通道可用）后
    /// 持久化并启动监听，随后立即执行首轮同步把项目内容拉到本地。
    /// </summary>
    /// <exception cref="InvalidOperationException">校验失败（中文原因）。</exception>
    public static async Task<SyncBinding> BindAsync(
        string localPath, string projectId, string projectName, CancellationToken ct = default) =>
        (await BindWithStatsAsync(localPath, projectId, projectName, ct).ConfigureAwait(false)).Binding;

    /// <summary>界面需要首轮统计，避免仅保存了配置就向用户宣告全部同步完成。</summary>
    public static async Task<(SyncBinding Binding, SyncCycleStats Stats)> BindWithStatsAsync(
        string localPath, string projectId, string projectName, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(localPath) || !Directory.Exists(localPath))
            throw new InvalidOperationException("绑定目录不存在，请先创建本地文件夹。");
        var normalizedPath = NormalizeLocalPath(localPath);
        CheckReviewRoot(normalizedPath);
        if (Path.GetPathRoot(normalizedPath) == normalizedPath)
            throw new InvalidOperationException("请为论文选择单独的文件夹，不能绑定整个驱动器。");
        if (string.IsNullOrWhiteSpace(projectId) || !ProjectIdRegex().IsMatch(projectId))
            throw new InvalidOperationException("项目标识格式非法，无法绑定。");

        // 一个本地目录/项目同一时刻至多一个绑定；目录也不允许互相嵌套（监听会重叠）
        ValidateBinding(normalizedPath, projectId);

        // 服务栈须在运行（mongo/web 容器可达），否则后续每轮同步都会失败
        if (!WslcInterop.IsAvailable)
            throw new InvalidOperationException("WSL 容器运行时不可用，无法建立同步。");
        if (!await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer).ConfigureAwait(false))
            throw new InvalidOperationException("Ayakaleaf 服务未在运行，请先启动服务再绑定。");

        // 项目可达性：mongo 树查询（同时验证项目存在与查询通道）
        var tree = await GetRemoteTreeAsync(projectId, ct).ConfigureAwait(false);
        if (tree is null)
            throw new InvalidOperationException("项目不存在或无法读取项目文件树，请确认项目标识。");

        // 容器执行通道往返一致性校验（FR-017 边界：特殊字符路径 / 通道可用性）
        if (!await WslcInterop.VerifyContainerPathRoundtripAsync(
                AyakaleafService.OverleafContainer, "/tmp/ayaka-sync-bind-probe.txt", ct).ConfigureAwait(false))
            throw new InvalidOperationException("容器执行通道不可用（写入校验失败），无法建立同步。");

        var binding = new SyncBinding
        {
            UserName = OverleafProjectContentService.CurrentUser,
            BindingId = Guid.NewGuid().ToString("N"),
            LocalPath = normalizedPath,
            ProjectId = projectId.ToLowerInvariant(),
            ProjectName = string.IsNullOrWhiteSpace(projectName) ? projectId : projectName,
            Direction = SyncDirection.Bidirectional,
            ConflictPolicy = SyncConflictPolicy.KeepBoth,
            Paused = false,
        };
        // 预检跨多个 await，落盘前必须再次检查，防止同时发起的绑定共用一个目录。
        lock (RuntimeGate)
        {
            ct.ThrowIfCancellationRequested();
            ValidateBinding(normalizedPath, projectId);
            SaveBinding(binding, create: true);
            _started = true;
            StartRuntime(binding);
        }
        try
        {
            var stats = await SyncNowAsync(binding.BindingId, ct).ConfigureAwait(false);
            return (binding, stats);
        }
        catch
        {
            Unbind(binding.BindingId);
            throw;
        }
    }

    private static void ValidateBinding(string normalizedPath, string projectId)
    {
        foreach (var existing in Config.Ayakaleaf.SyncBindings)
        {
            if (string.Equals(existing.ProjectId, projectId, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"项目已绑定到 {existing.LocalPath}，请先解除原绑定。");
            var existingPath = NormalizeLocalPath(existing.LocalPath);
            if (string.Equals(existingPath, normalizedPath, StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException($"目录已绑定到项目「{existing.ProjectName}」，请先解除原绑定。");
            if (IsAncestorPath(existingPath, normalizedPath) || IsAncestorPath(normalizedPath, existingPath))
                throw new InvalidOperationException("绑定目录与既有绑定目录嵌套，无法绑定（监听会互相干扰）。");
        }
    }

    /// <summary>解除绑定：停止监听并删除配置（本地文件与清单保留）。</summary>
    public static void Unbind(string bindingId)
    {
        BindingRuntime? runtime;
        lock (RuntimeGate)
        {
            if (Runtimes.Remove(bindingId, out runtime))
                DisposeRuntime(runtime);
        }
        lock (ConfigWriteGate)
        {
            var list = Config.Ayakaleaf.SyncBindings.Where(b => b.BindingId != bindingId).ToList();
            Config.Ayakaleaf.SyncBindings = list;
        }
        LogWrapper.Info($"[Ayakaleaf] 已解除本地同步绑定：{bindingId}");
    }

    /// <summary>暂停 / 恢复绑定（配置持久化，暂停期间不监听、不同步）。</summary>
    public static void SetPaused(string bindingId, bool paused)
    {
        var binding = GetBinding(bindingId) ?? throw new InvalidOperationException("同步绑定不存在或已解除。");
        binding.Paused = paused;
        SaveBinding(binding);
        lock (RuntimeGate)
        {
            if (Runtimes.TryGetValue(bindingId, out var runtime))
                runtime.Binding = binding;
        }
        LogWrapper.Info($"[Ayakaleaf] 本地同步{(paused ? "已暂停" : "已恢复")}：{binding.ProjectName}");
    }

    /// <summary>更新绑定（含最近同步时间）并持久化。总是写入新列表实例以强制落盘。</summary>
    private static void SaveBinding(SyncBinding binding, bool create = false)
    {
        lock (ConfigWriteGate)
        {
            var list = Config.Ayakaleaf.SyncBindings;
            var index = list.FindIndex(b => b.BindingId == binding.BindingId);
            if (index < 0 && !create) return; // 解绑后旧任务不能重新创建绑定。
            var copy = list.ToList();
            if (index >= 0) copy[index] = binding;
            else copy.Add(binding);
            Config.Ayakaleaf.SyncBindings = copy;
        }
    }

    private static void DisposeRuntime(BindingRuntime runtime)
    {
        runtime.Stopped.Cancel();
        lock (runtime)
        {
            runtime.Debounce?.Dispose();
            runtime.Debounce = null;
        }
        runtime.Poll?.Dispose();
        runtime.Poll = null;
        if (runtime.Watcher is not null)
        {
            runtime.Watcher.EnableRaisingEvents = false;
            runtime.Watcher.Dispose();
            runtime.Watcher = null;
        }
    }

    // ---------------- 同步周期 ----------------

    private static async Task<SyncCycleStats> RunCycleAsync(BindingRuntime runtime, CancellationToken ct, bool manual = false)
    {
        var binding = runtime.Binding;
        if (runtime.Stopped.IsCancellationRequested)
        {
            if (manual) throw new InvalidOperationException("同步绑定已解除。");
            return SyncCycleStats.Empty;
        }
        if (binding.Paused && !manual) return SyncCycleStats.Empty;
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ct, runtime.Stopped.Token);
        ct = lifetime.Token;
        ct.ThrowIfCancellationRequested();

        CheckReviewRoot(binding.LocalPath);
        var user = OverleafProjectContentService.CurrentUser;
        if (string.IsNullOrEmpty(user) || (!string.IsNullOrEmpty(binding.UserName) && binding.UserName != user))
        {
            if (manual) throw new InvalidOperationException("请登录建立此绑定的本地账号。");
            return SyncCycleStats.Empty;
        }
        // 服务栈未运行：仅后台安静跳过（轮询 30s 一次，避免日志与通知刷屏）
        if (!await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer).ConfigureAwait(false))
        {
            if (manual) throw new InvalidOperationException("服务未运行，请先启动服务再同步。");
            return SyncCycleStats.Empty;
        }

        ct.ThrowIfCancellationRequested();
        var pulled = 0;
        var pushed = 0;
        var conflicts = 0;
        var errors = 0;

        // 1) 会话（进程内缓存复用；Overleaf /login 限流为每邮箱 10 次/120 秒，禁止每轮重登）
        string sid;
        try
        {
            sid = await OverleafProjectContentService.LoginSessionAsync(ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            if (ex.Message.Contains("429", StringComparison.Ordinal))
            {
                runtime.BackoffStreak++;
                runtime.BackoffUntilUtc = DateTime.UtcNow.AddMinutes(BackoffMinutes(runtime.BackoffStreak));
            }
            RaiseError(runtime, "本地同步登录失败：" + ex.Message);
            if (manual) throw;
            return new SyncCycleStats(0, 0, 0, 1, ex.Message);
        }

        // 2) 拉取：下载项目 zip（路由打包前已 flush 文档缓存，内容必为最新）
        byte[] zipBytes;
        try
        {
            zipBytes = await DownloadProjectZipAsync(sid, binding.ProjectId, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            // HTTP 429：Overleaf zip 下载限流（10 次/60 秒，被拒请求同样计数），
            // 渐进退避避免固定短间隔重试反复撞限流
            if (ex.Message.Contains("429", StringComparison.Ordinal))
            {
                runtime.BackoffStreak++;
                var minutes = BackoffMinutes(runtime.BackoffStreak);
                runtime.BackoffUntilUtc = DateTime.UtcNow.AddMinutes(minutes);
                LogWrapper.Warn(
                    $"[Ayakaleaf][Sync] {binding.ProjectName}：服务端限流（HTTP 429），暂停同步 {minutes} 分钟后自动恢复");
            }
            RaiseError(runtime, ex.Message);
            if (manual) throw;
            return new SyncCycleStats(0, 0, 0, 1, ex.Message);
        }

        if (user != OverleafProjectContentService.CurrentUser) throw new InvalidOperationException("本地用户已切换。");
        if (string.IsNullOrEmpty(binding.UserName))
        {
            // 旧版绑定只在当前账号成功下载对应项目后迁移。
            binding.UserName = user;
            SaveBinding(binding);
        }
        // 本轮通过下载阶段：清零连续限流计数
        runtime.BackoffStreak = 0;

        CheckLocalTarget(binding.LocalPath, ManifestFileName);
        var manifest = LoadManifest(binding);
        DirectoryInfo? tempDir = null;
        try
        {
            ct.ThrowIfCancellationRequested();
            var remoteFiles = ExtractZipToTemp(zipBytes, out tempDir);
            if (!manual && runtime.Binding.Paused) return SyncCycleStats.Empty;
            // 3) 本地扫描 + 三方比对 → 应用远端变更 / 收集推送候选
            var localFiles = ScanLocalFiles(binding.LocalPath, ct);
            var baseline = new Dictionary<string, ManifestEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var item in manifest.Files) baseline.TryAdd(item.Path, item);
            var pushCandidates = new List<string>(); // 相对路径

            foreach (var (relPath, remoteAbs) in remoteFiles)
            {
                ct.ThrowIfCancellationRequested();
                if (!manual && runtime.Binding.Paused) break;
                RequireOwner(binding);
                var manifestEntry = baseline.GetValueOrDefault(relPath);
                var localAbs = Path.Combine(binding.LocalPath, relPath.Replace('/', Path.DirectorySeparatorChar));
                CheckLocalTarget(binding.LocalPath, relPath);
                var hasLocal = File.Exists(localAbs);
                var localSha = hasLocal ? HashLocalFile(localAbs, relPath) : null;
                var remoteSha = HashFile(remoteAbs, relPath);

                // 首次绑定或两端独立保存了相同结果，直接推进基线，保留本地换行。
                if (localSha == remoteSha)
                {
                    var remembered = manifestEntry?.Sha256 == remoteSha;
                    if (!remembered)
                        AddManifestEntry(manifest, relPath, remoteSha);
                    if (IsDocFile(relPath) && (!remembered || !File.Exists(BasePath(binding, relPath))))
                        Remember(binding, relPath, ReadText(remoteAbs));
                    continue;
                }

                // 远端未变时只推送本地修改。删除不传播，两端都变更时保留双方版本。
                if (manifestEntry != null && remoteSha == manifestEntry.Sha256)
                {
                    if (hasLocal) pushCandidates.Add(relPath);
                    continue;
                }

                if (ApplyRemoteFile(remoteAbs, localAbs, relPath, manifestEntry?.Sha256, out var backup))
                {
                    TrackConflict(runtime, relPath, backup!, manifestEntry?.Sha256);
                    conflicts++;
                    RaiseNotice(SyncNoticeKind.Conflict, runtime,
                        $"「{relPath}」两端内容不同。本地版本已保存为 .conflict- 副本，当前文件使用远端版本，请打开「冲突与活动」核对。");
                }
                else
                {
                    pulled++;
                    Record(runtime, "拉取", relPath, "协作版本已保存到本地");
                }
                if (IsDocFile(relPath)) Remember(binding, relPath, ReadText(remoteAbs));
                AddManifestEntry(manifest, relPath, remoteSha);
            }

            // 本地新增（远端与清单都没有）：推送候选
            foreach (var relPath in localFiles.Keys)
            {
                ct.ThrowIfCancellationRequested();
                if (remoteFiles.ContainsKey(relPath)) continue;
                // 已记录但远端删除的文件按约定只保留本地副本。后续修改需显式提示，
                // 防止用户以为保存成功，也避免自动复活协作者刚删除或重命名的文件。
                var previous = baseline.GetValueOrDefault(relPath);
                if (previous != null)
                {
                    if (HashFile(localFiles[relPath], relPath) != previous.Sha256)
                    {
                        RaiseError(runtime, $"「{relPath}」在远端已删除或改名，本地修改仍保留，请核对项目后再上传。");
                        errors++;
                    }
                    continue;
                }
                pushCandidates.Add(relPath);
            }

            // 4) 推送
            if (pushCandidates.Count > 0 && (manual || !runtime.Binding.Paused))
            {
                var tree = await GetRemoteTreeAsync(binding.ProjectId, ct).ConfigureAwait(false);
                if (tree is null)
                {
                    RaiseError(runtime, "读取项目文件树失败，本轮推送已跳过（拉取结果已生效）。");
                    errors++;
                }
                else
                {
                    string? csrf = null;
                    foreach (var relPath in pushCandidates)
                    {
                        ct.ThrowIfCancellationRequested();
                        if (!manual && runtime.Binding.Paused) break;
                        var localAbs = Path.Combine(
                            binding.LocalPath, relPath.Replace('/', Path.DirectorySeparatorChar));
                        try
                        {
                            CheckLocalTarget(binding.LocalPath, relPath);
                            RequireOwner(binding);
                            string sentHash;
                            string? sentText = null;
                            if (IsDocFile(relPath) && tree.Docs.TryGetValue(relPath, out var docId))
                            {
                                // ZIP 是本轮开始时的快照。推送前核对在线编辑器中的最新版本。
                                var current = await OverleafProjectContentService.ReadSyncDocAsync(
                                    binding.ProjectId, relPath, docId, user, ct).ConfigureAwait(false);
                                if (!remoteFiles.ContainsKey(relPath) ||
                                    HashText(current.Text) != baseline[relPath].Sha256)
                                {
                                    RaiseNotice(SyncNoticeKind.Info, runtime,
                                        $"「{relPath}」在本轮同步期间被协作者修改，本轮已跳过，请再次同步核对。");
                                    errors++;
                                    continue;
                                }
                                ct.ThrowIfCancellationRequested();
                                if (!manual && runtime.Binding.Paused) break;
                                if (!current.Writable) throw new InvalidOperationException("当前账号没有编辑权限。");
                                sentText = ReadText(localAbs) ?? throw new InvalidDataException("编码无效，请另存为 UTF-8。");
                                await OverleafProjectContentService.WriteSyncDocAsync(binding.ProjectId, relPath,
                                    current, sentText, false, user, ct).ConfigureAwait(false);
                                sentHash = HashText(sentText);
                            }
                            else
                            {
                                if (remoteFiles.ContainsKey(relPath) || tree.Files.ContainsKey(relPath) || tree.Docs.ContainsKey(relPath))
                                {
                                    RaiseNotice(SyncNoticeKind.Info, runtime,
                                        $"文件「{relPath}」已存在且不支持自动覆盖，请在工作台核对后手动替换。");
                                    errors++;
                                    continue;
                                }
                                if (csrf == null) (sid, csrf) = await OverleafProjectContentService.GetUploadSessionAsync(ct).ConfigureAwait(false);
                                // 新建文件上传和清单必须使用同一份数据，上传时编辑器仍可保存原件。
                                var snapshot = Path.Combine(tempDir!.FullName, Path.GetRandomFileName());
                                File.Copy(localAbs, snapshot);
                                sentHash = HashFile(snapshot, relPath);
                                if (IsDocFile(relPath)) sentText = ReadText(snapshot);
                                RequireOwner(binding);
                                await UploadFileAsync(sid, csrf, binding.ProjectId,
                                    tree.RootFolderId, relPath, snapshot, ct).ConfigureAwait(false);
                            }
                            Remember(binding, relPath, sentText);
                            Record(runtime, "推送", relPath, "已提交到协作项目");
                            AddManifestEntry(manifest, relPath, sentHash);
                            pushed++;
                        }
                        catch (OperationCanceledException)
                        {
                            throw;
                        }
                        catch (Exception ex)
                        {
                            LogWrapper.Warn(ex, $"[Ayakaleaf] 推送 {relPath} 失败（{binding.ProjectName}）");
                            RaiseError(runtime, $"推送「{relPath}」失败：" + ex.Message);
                            errors++;
                        }
                    }
                }
            }

            // 5) 清单与绑定时间落盘（清单仅在内容变化时写，避免每轮空转刷盘；
            //    清单写入也正是 watcher 自激循环的源头，见 OnWatcherEvent）
            ct.ThrowIfCancellationRequested();
            if (manifest.Dirty)
            {
                manifest.LastSyncAtUtc = DateTime.UtcNow;
                SaveManifest(binding, manifest);
            }
            if (pulled + pushed + conflicts > 0)
            {
                binding.LastSyncAtUtc = DateTime.UtcNow;
                SaveBinding(binding);
                lock (RuntimeGate)
                {
                    if (Runtimes.TryGetValue(binding.BindingId, out var rt)) rt.Binding = binding;
                }
            }

            var stats = new SyncCycleStats(pulled, pushed, conflicts, errors,
                errors > 0 ? $"{errors} 个文件同步失败，详见日志" : null);
            if (pulled + pushed + conflicts + errors > 0)
                LogWrapper.Info(
                    $"[Ayakaleaf] 本地同步完成（{binding.ProjectName}）：拉取 {pulled}，推送 {pushed}，冲突 {conflicts}，失败 {errors}");
            return stats;
        }
        finally
        {
            try { tempDir?.Delete(recursive: true); }
            catch { /* 临时目录清理失败不影响同步 */ }
        }
    }

    // ---------------- 拉取通道 ----------------

    /// <summary>下载项目 zip（委托共享内容服务；会话失效时由服务内部重登一次）。</summary>
    private static Task<byte[]> DownloadProjectZipAsync(string sid, string projectId, CancellationToken ct) =>
        OverleafProjectContentService.DownloadProjectZipAsync(sid, projectId, ct);

    /// <summary>
    /// 解压项目 zip 到临时目录。zip 内文件位于压缩包根部（镜像内
    /// ProjectZipStreamManager 以实体路径直挂 archive，实证 2026-11）。
    /// 路径无法在本地表示时中止，避免对不完整的快照执行同步。
    /// </summary>
    private static Dictionary<string, string> ExtractZipToTemp(byte[] zipBytes, out DirectoryInfo? tempDir)
    {
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        tempDir = null;
        if (zipBytes.Length == 0) throw new InvalidDataException("下载的项目压缩包为空，本轮同步已中止。");

        tempDir = Directory.CreateTempSubdirectory("ayaka-sync-");
        using var zip = new ZipArchive(new MemoryStream(zipBytes, writable: false), ZipArchiveMode.Read);
        foreach (var entry in zip.Entries)
        {
            if (entry.FullName.EndsWith('/')) continue; // 目录条目
            var relPath = NormalizeRelativePath(entry.FullName);
            if (relPath is null)
                throw new InvalidDataException($"项目路径无法在本地安全保存：{entry.FullName}");
            if (IsPrivatePath(relPath) || ConflictCopyRegex().IsMatch(Path.GetFileName(relPath))) continue;
            if (files.ContainsKey(relPath))
                throw new InvalidDataException($"项目存在本地无法区分的同名文件：{relPath}");
            var target = Path.Combine(tempDir.FullName, relPath.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            using var source = entry.Open();
            using var target2 = File.Create(target);
            source.CopyTo(target2);
            files[relPath] = target;
        }
        return files;
    }

    // ---------------- 推送通道 ----------------

    /// <summary>远端文件树（委托共享内容服务；已修正 rootFolder 单元素数组与根名路径前缀）。</summary>
    private static Task<ProjectTree?> GetRemoteTreeAsync(string projectId, CancellationToken ct) =>
        OverleafProjectContentService.GetProjectTreeAsync(projectId, ct);

    /// <summary>上传新文件为项目实体（委托共享内容服务；自动创建父目录，422 重名映射为明确错误）。</summary>
    private static Task UploadFileAsync(
        string sid, string csrf, string projectId, string rootFolderId, string relPath, string localAbsPath,
        CancellationToken ct) =>
        OverleafProjectContentService.UploadFileFromPathAsync(
            sid, csrf, projectId, rootFolderId, relPath, localAbsPath, ct);

    // ---------------- 清单 ----------------

    private sealed class SyncManifest
    {
        public int Version { get; set; } = 1;
        public string ProjectId { get; set; } = "";
        public DateTime LastSyncAtUtc { get; set; } = default;
        public List<ManifestEntry> Files { get; set; } = [];

        /// <summary>本轮周期内清单内容是否发生变化（字段不参与序列化）；仅在变化时落盘。</summary>
        public bool Dirty;
    }

    private sealed class ManifestEntry
    {
        public string Path { get; set; } = "";
        public string Sha256 { get; set; } = "";
        public long Size { get; set; }
        public string Kind { get; set; } = "doc";
    }

    private static string ManifestPath(SyncBinding binding) =>
        Path.Combine(binding.LocalPath, ManifestFileName);

    private static SyncManifest LoadManifest(SyncBinding binding)
    {
        try
        {
            var path = ManifestPath(binding);
            if (!File.Exists(path)) return new SyncManifest { ProjectId = binding.ProjectId };
            var manifest = JsonSerializer.Deserialize<SyncManifest>(File.ReadAllText(path));
            if (manifest?.Files is not null && SamePath(manifest.ProjectId, binding.ProjectId) &&
                manifest.Files.All(f => f != null && !string.IsNullOrEmpty(f.Path) && !string.IsNullOrEmpty(f.Sha256)))
                return manifest;
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, $"[Ayakaleaf] 同步清单读取失败，按空清单处理（{binding.ProjectName}）");
        }
        return new SyncManifest { ProjectId = binding.ProjectId };
    }

    private static void SaveManifest(SyncBinding binding, SyncManifest manifest)
    {
        try
        {
            var path = ManifestPath(binding);
            var json = JsonSerializer.Serialize(manifest, new JsonSerializerOptions { WriteIndented = true });
            // 先写临时文件再原子替换：同步中途断电/退出不会留下半个清单
            var temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temp, json);
                File.Move(temp, path, overwrite: true);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        catch (Exception ex)
        {
            throw new IOException($"同步清单写入失败（{binding.ProjectName}）：{ex.Message}", ex);
        }
    }

    private static bool SamePath(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static void AddManifestEntry(SyncManifest manifest, string relPath, string sha256)
    {
        var entry = manifest.Files.FirstOrDefault(f => SamePath(f.Path, relPath));
        if (entry is null)
        {
            entry = new ManifestEntry { Path = relPath };
            manifest.Files.Add(entry);
        }
        entry.Sha256 = sha256;
        entry.Size = 0;
        entry.Kind = IsDocFile(relPath) ? "doc" : "file";
        manifest.Dirty = true;
    }

    // 不跟随项目内指向其他工作目录的链接，避免拉取时覆盖目录外的文件。
    private static void CheckLocalTarget(string root, string relative)
    {
        var current = root;
        foreach (var part in relative.Split('/'))
        {
            current = Path.Combine(current, part);
            try
            {
                if ((File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
                    throw new IOException($"同步路径包含符号链接或目录联接：{relative}");
            }
            catch (FileNotFoundException) { return; }
            catch (DirectoryNotFoundException) { return; }
        }
    }

    // ---------------- 文件工具 ----------------

    /// <summary>本地扫描：绑定目录全部文件（清单 / 冲突副本 / 编译产物 / 系统杂项除外）。</summary>
    private static Dictionary<string, string> ScanLocalFiles(string root, CancellationToken ct)
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var pending = new Stack<string>();
        pending.Push(root);
        while (pending.TryPop(out var folder))
        {
            ct.ThrowIfCancellationRequested();
            foreach (var item in new DirectoryInfo(folder).EnumerateFileSystemInfos())
            {
                if ((item.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                var relPath = NormalizeRelativePath(Path.GetRelativePath(root, item.FullName));
                if (relPath == null) continue;
                if (item is DirectoryInfo)
                {
                    if (!IsPrivatePath(relPath)) pending.Push(item.FullName);
                }
                else if (!IsExcludedLocalFile(relPath)) result.Add(relPath, item.FullName);
            }
        }
        return result;
    }

    /// <summary>同步清单和版本管理目录不得作为项目文件收发。</summary>
    private static bool IsPrivatePath(string relPath) =>
        relPath.Split('/').Any(part => part.StartsWith(ManifestFileName, StringComparison.OrdinalIgnoreCase) ||
            part.Equals(".git", StringComparison.OrdinalIgnoreCase) ||
            part.Equals(".hg", StringComparison.OrdinalIgnoreCase) ||
            part.Equals(".svn", StringComparison.OrdinalIgnoreCase));

    internal static bool IsExcludedLocalFile(string relPath)
    {
        if (IsPrivatePath(relPath)) return true;
        var fileName = Path.GetFileName(relPath);
        if (ConflictCopyRegex().IsMatch(fileName)) return true;
        if (fileName is "Thumbs.db" or "desktop.ini") return true;
        if (fileName.StartsWith("~$", StringComparison.Ordinal)) return true; // Office 锁定文件
        if (fileName.EndsWith(".synctex.gz", StringComparison.OrdinalIgnoreCase) ||
            fileName.EndsWith(".synctex(busy)", StringComparison.OrdinalIgnoreCase)) return true;
        var extension = Path.GetExtension(fileName).ToLowerInvariant();
        return extension is
            ".aux" or ".bbl" or ".blg" or ".fdb_latexmk" or ".fls" or ".lof" or ".log" or ".lot" or
            ".nav" or ".out" or ".snm" or ".toc" or ".vrb" or ".xdv";
    }

    /// <summary>文本文档判定（委托共享内容服务；与 doc-updater setDoc / 上传分流共用同一规则）。</summary>
    internal static bool IsDocFile(string relPath) => OverleafProjectContentService.IsDocFile(relPath);

    /// <summary>
    /// 计算同步用哈希：文本文档先统一换行为 LF 再哈希（远端文档恒为 LF，
    /// 本地 Windows 编辑器 CRLF 保存不会造成虚假差异）；二进制按原始字节。
    /// </summary>
    private static string HashText(string content) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content.Replace("\r\n", "\n"))));

    // 严格解码，避免用替代字符覆盖原稿。保留原有的 UTF-8、UTF-16、UTF-32 BOM 支持。
    private static string? DecodeDocument(ReadOnlySpan<byte> bytes)
    {
        try
        {
            if (bytes.StartsWith(Encoding.UTF8.Preamble)) bytes = bytes[Encoding.UTF8.Preamble.Length..];
            else
            {
                foreach (var encoding in BomEncodings)
                    if (bytes.StartsWith(encoding.Preamble)) return encoding.GetString(bytes[encoding.Preamble.Length..]);
            }
            return StrictUtf8.GetString(bytes);
        }
        catch (DecoderFallbackException) { return null; }
    }

    private static readonly UTF8Encoding StrictUtf8 = new(false, true);
    private static readonly Encoding[] BomEncodings =
    [
        new UTF32Encoding(false, true, true), new UTF32Encoding(true, true, true),
        new UnicodeEncoding(false, true, true), new UnicodeEncoding(true, true, true)
    ];

    private static string HashFile(string absPath, string relPath)
    {
        if (!IsDocFile(relPath))
        {
            using var stream = File.OpenRead(absPath);
            return Convert.ToHexString(SHA256.HashData(stream));
        }
        var bytes = File.ReadAllBytes(absPath);
        var text = DecodeDocument(bytes);
        return text == null ? Convert.ToHexString(SHA256.HashData(bytes)) : HashText(text);
    }

    private static string HashLocalFile(string absPath, string relPath) => HashFile(absPath, relPath);

    /// <summary>同目录原子替换。用替换瞬间的旧文件判断冲突，保留比对后刚保存的编辑。</summary>
    internal static bool ApplyRemoteFile(string source, string target, string relative, string? baseline) =>
        ApplyRemoteFile(source, target, relative, baseline, out _);

    private static bool ApplyRemoteFile(string source, string target, string relative, string? baseline, out string? backup)
    {
        backup = null;
        var dir = Path.GetDirectoryName(target)!;
        Directory.CreateDirectory(dir);
        var staged = Path.Combine(dir, ManifestFileName + "." + Guid.NewGuid().ToString("N") + ".tmp");
        try
        {
            File.Copy(source, staged);
            if (!File.Exists(target))
            {
                // 若用户刚新建同名文件，禁止覆盖，下一轮重新比对。
                File.Move(staged, target);
                return false;
            }

            var name = Path.GetFileNameWithoutExtension(target);
            var extension = Path.GetExtension(target);
            var stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            var prefix = Path.Combine(dir, $"{name}{ConflictInfix}{stamp}");
            backup = prefix + extension;
            for (int i = 2; File.Exists(backup); i++) backup = $"{prefix}-{i}{extension}";
            File.Replace(staged, target, backup);
            // 备份只有与上次同步的版本一致时才能清理。读取失败也必须保留。
            if (baseline == null || HashFile(backup, relative) != baseline) return true;
            File.Delete(backup);
            return false;
        }
        finally { if (File.Exists(staged)) File.Delete(staged); }
    }

    /// <summary>相对路径规范化：统一 / 分隔、保留合法前导空格；含 .. 或空段返回 null。</summary>
    internal static string? NormalizeRelativePath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var segments = raw.Replace('\\', '/').Split('/');
        if (segments.Any(s => s.Length == 0 || s.EndsWith(' ') || s.EndsWith('.'))) return null;
        if (segments.Any(s => s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) return null;
        return string.Join('/', segments);
    }

    private static string NormalizeLocalPath(string path) =>
        Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));

    /// <summary>ancestor 是否是 descendant 的严格祖先目录（大小写不敏感，Windows 文件系统）。</summary>
    private static bool IsAncestorPath(string ancestor, string descendant)
    {
        var a = ancestor.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
        return descendant.StartsWith(a, StringComparison.OrdinalIgnoreCase);
    }

    // ---------------- 通知 ----------------

    private static void RaiseNotice(SyncNoticeKind kind, BindingRuntime runtime, string message)
    {
        if (kind == SyncNoticeKind.Info) Record(runtime, "已跳过", "", message);
        var notice = new SyncNotice(kind, runtime.Binding.BindingId, runtime.Binding.ProjectName, message);
        LogWrapper.Info($"[Ayakaleaf][Sync] {kind}: {message}");
        NoticeReceived?.Invoke(notice);
    }

    /// <summary>错误通知（节流：同一绑定 10 分钟内不重复提示同类错误，避免后台轮询刷屏）。</summary>
    private static void RaiseError(BindingRuntime runtime, string message)
    {
        LogWrapper.Warn($"[Ayakaleaf][Sync] {runtime.Binding.ProjectName}：{message}");
        var now = DateTime.UtcNow;
        lock (runtime)
        {
            if (now - runtime.LastErrorNoticeUtc < ErrorNoticeThrottle &&
                runtime.LastErrorMessage == message)
                return;
            runtime.LastErrorNoticeUtc = now;
            runtime.LastErrorMessage = message;
        }
        Record(runtime, "失败", "", message);
        NoticeReceived?.Invoke(new SyncNotice(
            SyncNoticeKind.Error, runtime.Binding.BindingId, runtime.Binding.ProjectName, message));
    }
}
