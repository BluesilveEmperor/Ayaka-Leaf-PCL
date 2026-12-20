using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Logging;
using PCL.Core.Utils.OS;

namespace PCL.Core.Ayakaleaf;

/// <summary>仅在确认会话空闲后压缩存储盘和本产品的 VHD 卷。调用方持有磁盘操作锁。</summary>
internal static class VhdxCompactionService
{
    internal static async Task<string> CompactIdleAsync(string directory, Action<string> progress, CancellationToken ct)
    {
        var names = AyakaleafService.DataVolumes.Append(AyakaleafService.GitBridgeVolume);
        var files = names.Select(n => Path.Combine(directory, "volumes", n + ".vhdx"))
            .Prepend(Path.Combine(directory, "storage.vhdx")).Where(File.Exists).ToArray();
        if (files.Length == 0 || files.Any(f => File.GetAttributes(f).HasFlag(FileAttributes.ReparsePoint)))
            throw new IOException("磁盘文件缺失或为链接，已跳过压缩。");
        var before = files.Sum(f => new FileInfo(f).Length);
        await DiskMaintenanceService.TrimAsync(progress, ct).ConfigureAwait(false);
        progress("正在释放 WSLC 会话…");
        using var offline = WslcInterop.EnterOffline();
        await ReleaseSessionAsync(files, ct).ConfigureAwait(false);
        progress(ProcessInterop.IsAdmin() ? "正在压缩虚拟磁盘…" : "正在压缩虚拟磁盘，请确认管理员授权…");
        await CompactAsync(files, ct).ConfigureAwait(false);
        var reclaimed = Math.Max(0, before - files.Sum(f => new FileInfo(f).Length));
        LogWrapper.Info($"[Ayakaleaf] 虚拟磁盘压缩完成，回收 {reclaimed / 1048576d:F0} MB");
        return $"Windows 已回收 {DiskMaintenanceService.FormatSize(reclaimed)}。";
    }

    internal static async Task ReleaseSessionAsync(string[] files, CancellationToken ct)
    {
        // 在独占命令通道中再做一次检查，防止扫描和用户确认之间有服务启动。
        var list = await WslcInterop.RunOfflineAsync("list -q", 15_000, ct).ConfigureAwait(false);
        if (!list.IsSuccess || !string.IsNullOrWhiteSpace(list.Stdout))
            throw new InvalidOperationException("仍有容器运行或状态未知，已取消磁盘维护。");
        var stop = await WslcInterop.RunOfflineAsync("system session terminate", 60_000, ct).ConfigureAwait(false);
        if (!stop.IsSuccess) throw new IOException("无法释放 WSLC 会话。" + stop.ErrorText.Trim());
        for (var i = 0; i < 30; i++)
        {
            ct.ThrowIfCancellationRequested();
            if (files.All(CanOpenExclusive)) return;
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
        throw new IOException("虚拟磁盘仍被占用，请稍后重试。");
    }

    private static bool CanOpenExclusive(string path)
    {
        try
        {
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
            return true;
        }
        catch (IOException) { return false; }
    }

    private static async Task CompactAsync(string[] files, CancellationToken ct)
    {
        // 脚本只读共享，避免并发进程改写。直接调用系统 diskpart，检查真实退出码。
        var path = Path.Combine(Path.GetTempPath(), $"ayaka-{Guid.NewGuid():N}.txt");
        var script = new StringBuilder();
        foreach (var file in files)
        {
            if (file.IndexOfAny(['\r', '\n', '"']) >= 0) throw new IOException("磁盘路径无效。");
            script.AppendLine($"select vdisk file=\"{file}\"");
            // compact vdisk 支持已分离的动态磁盘，避免中途失败留下挂载盘。
            script.AppendLine("compact vdisk");
        }
        try
        {
            var content = Encoding.Default.GetBytes(script.ToString());
            await using (var writer = new FileStream(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await writer.WriteAsync(content, ct).ConfigureAwait(false);
            using var file = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            var actual = new byte[content.Length];
            file.ReadExactly(actual);
            if (file.Length != actual.Length || !content.AsSpan().SequenceEqual(actual))
                throw new IOException("磁盘维护脚本已变化，已取消压缩。");
            var elevated = !ProcessInterop.IsAdmin();
            var psi = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "diskpart.exe"), $"/s \"{path}\"")
            {
                UseShellExecute = elevated,
                Verb = elevated ? "runas" : "",
                WindowStyle = ProcessWindowStyle.Hidden,
                CreateNoWindow = true
            };
            ct.ThrowIfCancellationRequested();
            using var process = Process.Start(psi) ?? throw new IOException("无法启动 diskpart。");
            // 压缩期间不能强杀 diskpart 或提前允许下一次 WSLC 操作。
            await process.WaitForExitAsync().ConfigureAwait(false);
            if (process.ExitCode != 0)
                throw new IOException($"磁盘压缩未完成，diskpart 退出码 {process.ExitCode}。");
        }
        catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            throw new IOException("已取消管理员授权，未压缩磁盘。", ex);
        }
        finally
        {
            try { File.Delete(path); } catch (IOException) { }
        }
    }
}
