using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.Logging;

namespace PCL.Core.Ayakaleaf;

public sealed record SessionDisk(string Name, long FileBytes, long? UsedBytes)
{
    // 文件系统元数据、块对齐等同样计入差额，不能承诺都能回收。
    public long? GapBytes => UsedBytes is long used ? Math.Max(0, FileBytes - used) : null;
}

public sealed record DiskSnapshot(string Directory, long FreeBytes, IReadOnlyList<SessionDisk> Disks,
    IReadOnlyDictionary<string, long> Metrics, long ArchiveBytes, string? Warning, bool Idle)
{
    public long TotalBytes => Disks.Sum(d => d.FileBytes);
    public long? EstimatedGap => Disks.Any(d => d.GapBytes.HasValue)
        ? Disks.Sum(d => d.GapBytes ?? 0) : null;
}

public static class DiskMaintenanceService
{
    // UI、MCP 和定时刷新可能同时进入。所有修改磁盘的主流程共用同一把锁，不排队。
    private static int _busy;
    public static bool Busy => Volatile.Read(ref _busy) != 0;
    internal static IDisposable BeginOperation()
    {
        if (Interlocked.CompareExchange(ref _busy, 1, 0) != 0)
            throw new InvalidOperationException("正在执行服务或磁盘操作，请完成后重试。");
        return new Scope();
    }

    private sealed class Scope : IDisposable
    {
        public void Dispose() => Volatile.Write(ref _busy, 0);
    }

    private static readonly Lazy<string> Script = new(() =>
    {
        using var stream = typeof(DiskMaintenanceService).Assembly
            .GetManifestResourceStream("PCL.Core.Ayakaleaf.Assets.disk-maintenance.sh")
            ?? throw new IOException("缺少磁盘维护脚本。");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd().ReplaceLineEndings("\n").TrimEnd() + "\n";
    });

    public static int CacheHours => Math.Clamp(Config.Ayakaleaf.CompileCacheHours, 1, 168);
    public static int OutputMinutes => Math.Clamp(Config.Ayakaleaf.OutputCacheMinutes, 5, 90);
    public static string FormatSize(long? bytes)
    {
        if (!bytes.HasValue) return "—";
        if (bytes == 0) return "0 B";
        string[] units = ["B", "KiB", "MiB", "GiB", "TiB"];
        var size = (double)bytes.Value;
        var i = 0;
        while (size >= 1024 && i < units.Length - 1) { size /= 1024; i++; }
        return $"{size:0.##} {units[i]}";
    }

    internal static async Task<string> ResolveSessionAsync(CancellationToken ct)
    {
        var path = await AyakaleafService.GetVolumeHostPathAsync("overleaf_data", ct).ConfigureAwait(false);
        var volumes = Directory.GetParent(path);
        if (volumes?.Parent is not { } session || !volumes.Name.Equals("volumes", StringComparison.OrdinalIgnoreCase)
            || !Path.GetFileName(path).Equals("overleaf_data.vhdx", StringComparison.OrdinalIgnoreCase)
            || !File.Exists(path) || !File.Exists(Path.Combine(session.FullName, "storage.vhdx")))
            throw new IOException("无法定位 WSLC 会话磁盘，请先部署运行时。");
        return session.FullName;
    }

    internal static IEnumerable<FileInfo> Files(string directory) =>
        new DirectoryInfo(directory).EnumerateFiles("*.vhdx")
            .Concat(new DirectoryInfo(Path.Combine(directory, "volumes")).EnumerateFiles("*.vhdx"));

    internal static async Task<bool> IsIdleAsync(CancellationToken ct)
    {
        var r = await WslcInterop.RunAsync("list -q", 15000, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (!r.IsSuccess) throw new IOException("无法确认 WSLC 容器状态，已取消维护。");
        return string.IsNullOrWhiteSpace(r.Stdout);
    }

    internal static async Task RequireIdleAsync(CancellationToken ct)
    {
        if (!await IsIdleAsync(ct).ConfigureAwait(false))
            throw new InvalidOperationException("请先停止此 WSLC 会话中的所有容器，再执行磁盘维护。");
    }

    internal static bool OnlyOwnContainers(string jsonLines)
    {
        try
        {
            foreach (var line in jsonLines.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
            {
                using var doc = JsonDocument.Parse(line);
                var item = doc.RootElement;
                if (item.ValueKind != JsonValueKind.Object || !item.TryGetProperty("Names", out var name)
                    || name.ValueKind != JsonValueKind.String || name.GetString() is not
                        (AyakaleafService.MongoContainer or AyakaleafService.RedisContainer
                        or AyakaleafService.OverleafContainer or AyakaleafService.GitBridgeContainer)) return false;
            }
            return true;
        }
        catch (JsonException) { return false; }
    }

    internal static Dictionary<string, long> ParseMetrics(string text)
    {
        var metrics = new Dictionary<string, long>(StringComparer.Ordinal);
        foreach (var line in text.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var parts = line.Split('=', 2);
            if (parts.Length == 2 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var value))
                metrics[parts[0]] = value;
        }
        if (!metrics.Remove("done", out var result) || result != 0)
            throw new IOException("WSLC 未返回完整的磁盘统计。");
        return metrics;
    }

    private static Task<Dictionary<string, long>> RunScriptAsync(string mode, CancellationToken ct) =>
        InvokeScriptAsync(mode, CacheHours, OutputMinutes, ct);

    internal static Task<Dictionary<string, long>> ProbeSessionAsync(int hours, int minutes, CancellationToken ct) =>
        InvokeScriptAsync("scan", hours, minutes, ct);

    private static async Task<Dictionary<string, long>> InvokeScriptAsync(string mode, int hours, int minutes,
        CancellationToken ct)
    {
        var r = await WslcInterop.RunStreamingAsync(
            $"system session run bash -s -- {mode} {hours} {minutes}", null, null,
            mode == "scan" ? 60_000 : 180_000, ct, Script.Value).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (!r.IsSuccess)
            throw new IOException($"WSLC 磁盘操作未完成（{mode}，退出码 {r.ExitCode}）。请检查会话及数据卷挂载状态。");
        return ParseMetrics(r.Stdout);
    }

    internal static string? WarningFor(long total, long free, int limit)
    {
        if (limit <= 0) return null;
        if (free < (5L << 30)) return $"存储盘仅剩 {FormatSize(free)}，请尽快释放空间。";
        return total >= ((long)limit << 30) ? $"WSLC 虚拟磁盘已占用 {FormatSize(total)}，达到 {limit} GiB 提醒值。" : null;
    }

    // 日常提醒只读宿主机文件大小，不做 du 或启动已停止的会话。
    public static async Task<string?> CheckWarningAsync(CancellationToken ct = default)
    {
        var limit = Config.Ayakaleaf.DiskWarningGiB;
        if (limit <= 0 || Busy) return null;
        var dir = await ResolveSessionAsync(ct).ConfigureAwait(false);
        return WarningFor(Files(dir).Sum(f => f.Length), new DriveInfo(dir).AvailableFreeSpace, limit);
    }

    public static async Task<DiskSnapshot> ScanAsync(CancellationToken ct = default)
    {
        if (Busy) throw new InvalidOperationException("服务或磁盘操作结束后请刷新。");
        var dir = await ResolveSessionAsync(ct).ConfigureAwait(false);
        var idle = await IsIdleAsync(ct).ConfigureAwait(false);
        Dictionary<string, long> metrics;
        try { metrics = await ProbeSessionAsync(CacheHours, OutputMinutes, ct).ConfigureAwait(false); }
        catch (IOException ex)
        {
            LogWrapper.Info("[Ayakaleaf] " + ex.Message);
            metrics = new();
        }
        var volumes = Path.Combine(dir, "volumes");
        var disks = Files(dir).OrderByDescending(f => f.Length).Select(f =>
        {
            var name = Path.GetFileNameWithoutExtension(f.Name);
            var key = f.DirectoryName == volumes && name == "storage" ? "" : "fs." + name;
            return new SessionDisk(name, f.Length, metrics.TryGetValue(key, out var used) ? used : null);
        }).ToList();
        var free = new DriveInfo(dir).AvailableFreeSpace;
        var packages = Path.Combine(AyakaleafService.RuntimeDirectory, "images");
        var archiveSize = Directory.Exists(packages)
            ? new DirectoryInfo(packages).EnumerateFiles("*.tar*").Sum(f => f.Length) : 0;
        return new DiskSnapshot(dir, free, disks, metrics, archiveSize,
            WarningFor(disks.Sum(d => d.FileBytes), free, Config.Ayakaleaf.DiskWarningGiB), idle);
    }

    public static async Task<string> MaintainIdleAsync(bool clean, bool compact, Action<string> progress,
        CancellationToken ct = default)
    {
        using var operation = BeginOperation();
        return await MaintainAsync(clean, compact, progress, ct).ConfigureAwait(false);
    }

    internal static async Task AfterStopAsync(Action<string> progress, bool manualClean, CancellationToken ct)
    {
        try
        {
            var message = await MaintainAsync(manualClean || Config.Ayakaleaf.CleanCacheOnStop,
                Config.Ayakaleaf.CompactVhdxOnStop, progress, ct).ConfigureAwait(false);
            if (message.Length > 0) progress(message);
        }
        catch (Exception ex) when (!manualClean && ex is not OperationCanceledException)
        {
            LogWrapper.Warn(ex, "[Ayakaleaf] 停止服务后磁盘维护未完成");
            progress("停止后维护未完成。" + ex.Message);
        }
    }

    private static async Task<string> MaintainAsync(bool clean, bool compact, Action<string> progress,
        CancellationToken ct)
    {
        if (!clean && !compact) return "";
        await RequireIdleAsync(ct).ConfigureAwait(false);
        var dir = await ResolveSessionAsync(ct).ConfigureAwait(false);
        string summary = "";
        if (clean)
        {
            progress("正在检查过期编译缓存…");
            try { summary = await CleanIdleAsync(ct).ConfigureAwait(false); }
            catch (IOException ex) when (compact)
            {
                LogWrapper.Warn(ex, "[Ayakaleaf] 缓存清理未完成，继续压缩");
                summary = "缓存清理未完成，请检查数据卷。";
            }
        }
        if (!compact) return summary;
        try { return summary + await VhdxCompactionService.CompactIdleAsync(dir, progress, ct).ConfigureAwait(false); }
        catch (Exception ex) when (summary.Length > 0 && ex is not OperationCanceledException)
        {
            throw new IOException(summary + "压缩未完成。" + ex.Message, ex);
        }
    }

    private static async Task<string> CleanIdleAsync(CancellationToken ct)
    {
        await RequireIdleAsync(ct).ConfigureAwait(false);
        var result = await RunScriptAsync("clean", ct).ConfigureAwait(false);
        if (!result.TryGetValue("count", out var count) || !result.TryGetValue("eligible", out var size))
            throw new IOException("未能确认缓存清理结果，请重新扫描。");
        var message = $"已清理 {count} 个过期缓存目录，卷内释放约 {FormatSize(size)}。";
        LogWrapper.Info("[Ayakaleaf] " + message);
        return message;
    }

    internal static async Task TrimAsync(Action<string> progress, CancellationToken ct)
    {
        progress("正在向虚拟磁盘标记空闲块（TRIM）…");
        try { await RunScriptAsync("trim", ct).ConfigureAwait(false); }
        catch (IOException ex) { LogWrapper.Info("[Ayakaleaf] 已跳过 TRIM，继续压缩。" + ex.Message); }
    }
}
