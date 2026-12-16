using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.Logging;
using PCL.Core.Utils.OS;

namespace PCL.Core.Ayakaleaf;

/// <summary>
/// wslc 会话虚拟磁盘自动压缩（停止服务后触发）。
/// 容器全部停止后终止 wslc 会话以释放 .vhdx 句柄，再经 diskpart
/// 「compact vdisk」回收宿主机空间。压缩需要管理员权限：启动器已提权时直接执行，
/// 否则经 UAC 弹窗请求一次确认。全程 best-effort：任何失败只记日志，不影响停止流程。
/// </summary>
public static class VhdxCompactionService
{
    /// <summary>diskpart 压缩整批 .vhdx 的超时（动态盘体积大，放宽到 15 分钟）。</summary>
    private static readonly TimeSpan CompactTimeout = TimeSpan.FromMinutes(15);

    /// <summary>终止会话后等待 .vhdx 句柄释放的上限。</summary>
    private static readonly TimeSpan UnlockTimeout = TimeSpan.FromSeconds(15);

    /// <summary>
    /// 停止服务后执行：终止会话并压缩会话目录下的全部 .vhdx。不抛出异常。
    /// </summary>
    public static async Task RunAfterStopAsync(Action<string> progress, CancellationToken ct = default)
    {
        if (!Config.Ayakaleaf.CompactVhdxOnStop)
            return;
        try
        {
            progress("正在检查虚拟磁盘状态…");
            var sessionDir = await ResolveSessionDirAsync(ct);
            if (sessionDir is null)
            {
                LogWrapper.Info("[Ayakaleaf] 未找到 wslc 会话数据卷，跳过虚拟磁盘压缩");
                return;
            }

            if (await AnyContainerRunningAsync(ct))
            {
                LogWrapper.Info("[Ayakaleaf] 仍有 wslc 容器在运行，跳过本次虚拟磁盘压缩");
                return;
            }

            var vhdxFiles = CollectVhdxFiles(sessionDir);
            if (vhdxFiles.Count == 0)
                return;
            var beforeBytes = TotalSize(vhdxFiles);

            progress("正在释放 wslc 会话…");
            var terminate = await WslcInterop.RunAsync("system session terminate", 60000, ct);
            if (!terminate.IsSuccess)
                LogWrapper.Warn($"[Ayakaleaf] 终止 wslc 会话返回 exit={terminate.ExitCode}：{terminate.ErrorText?.Trim()}");
            if (!await WaitForUnlockAsync(vhdxFiles, UnlockTimeout, ct))
            {
                LogWrapper.Warn("[Ayakaleaf] .vhdx 句柄未释放（会话仍在占用），跳过虚拟磁盘压缩");
                return;
            }

            progress(ProcessInterop.IsAdmin()
                ? "正在压缩虚拟磁盘（约需 1–10 分钟，期间请勿启动服务）…"
                : "正在压缩虚拟磁盘（请在 UAC 弹窗中确认；约需 1–10 分钟）…");
            var (ok, output) = await CompactAsync(vhdxFiles, ct);
            if (!ok)
            {
                LogWrapper.Warn($"[Ayakaleaf] 虚拟磁盘压缩未完成：{output}");
                return;
            }

            var reclaimedMb = (beforeBytes - TotalSize(vhdxFiles)) / 1024.0 / 1024.0;
            LogWrapper.Info($"[Ayakaleaf] 虚拟磁盘压缩完成，回收 {reclaimedMb:F0} MB");
            progress($"虚拟磁盘压缩完成，回收 {reclaimedMb:F0} MB");
        }
        catch (OperationCanceledException)
        {
            // 停止流程被取消：直接放弃压缩
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "[Ayakaleaf] 停止服务后压缩虚拟磁盘失败（不影响服务）");
        }
    }

    /// <summary>经 overleaf_data 数据卷定位 wslc 会话目录（volumes 目录的上级）。</summary>
    private static async Task<string?> ResolveSessionDirAsync(CancellationToken ct)
    {
        try
        {
            var hostPath = await AyakaleafService.GetVolumeHostPathAsync("overleaf_data");
            // <会话目录>\volumes\<卷>.vhdx → <会话目录>
            var volumesDir = Path.GetDirectoryName(hostPath);
            var sessionDir = volumesDir is null ? null : Path.GetDirectoryName(volumesDir);
            return sessionDir is not null && Directory.Exists(sessionDir) ? sessionDir : null;
        }
        catch (Exception ex)
        {
            LogWrapper.Info("[Ayakaleaf] 定位 wslc 会话目录失败：" + ex.Message);
            return null;
        }
    }

    /// <summary>是否还有任何 wslc 容器在运行（跨容器检查，避免终止会话误伤其他工作负载）。</summary>
    private static async Task<bool> AnyContainerRunningAsync(CancellationToken ct)
    {
        var r = await WslcInterop.RunAsync("list --format json", 30000, ct);
        if (!r.IsSuccess)
            return true; // 状态未知时保守处理，跳过压缩
        return r.Stdout.Split('\n').Any(line => line.TrimStart().StartsWith('{'));
    }

    /// <summary>收集会话目录下的全部 .vhdx（存储盘 + 数据卷），排除用途固定且体积可忽略的 swap 盘。</summary>
    private static List<string> CollectVhdxFiles(string sessionDir)
    {
        var files = new List<string>();
        try
        {
            files.AddRange(Directory.EnumerateFiles(sessionDir, "*.vhdx"));
            var volumesDir = Path.Combine(sessionDir, "volumes");
            if (Directory.Exists(volumesDir))
                files.AddRange(Directory.EnumerateFiles(volumesDir, "*.vhdx"));
        }
        catch (Exception ex)
        {
            LogWrapper.Info("[Ayakaleaf] 枚举 .vhdx 文件失败：" + ex.Message);
        }
        return files
            .Where(f => !f.EndsWith("swap.vhdx", StringComparison.OrdinalIgnoreCase))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>轮询等待全部 .vhdx 可独占打开（会话已退出、句柄已释放）。</summary>
    private static async Task<bool> WaitForUnlockAsync(List<string> files, TimeSpan timeout, CancellationToken ct)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (true)
        {
            if (files.All(CanOpenExclusive))
                return true;
            if (DateTime.UtcNow >= deadline)
                return false;
            await Task.Delay(500, ct);
        }
    }

    private static bool CanOpenExclusive(string path)
    {
        try
        {
            using var _ = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>生成 diskpart 脚本压缩全部 .vhdx；返回 (是否成功, 输出/错误文本)。</summary>
    private static async Task<(bool Ok, string Output)> CompactAsync(List<string> files, CancellationToken ct)
    {
        var scriptPath = Path.Combine(Path.GetTempPath(), "ayakaleaf-vhdx-compact.txt");
        var outputPath = Path.Combine(Path.GetTempPath(), "ayakaleaf-vhdx-compact.out.txt");
        var sb = new StringBuilder();
        foreach (var file in files)
        {
            sb.AppendLine($"select vdisk file=\"{file}\"");
            sb.AppendLine("attach vdisk readonly");
            sb.AppendLine("compact vdisk");
            sb.AppendLine("detach vdisk");
        }
        await File.WriteAllTextAsync(scriptPath, sb.ToString(), Encoding.Default, ct);
        try
        {
            var output = ProcessInterop.IsAdmin()
                ? await RunDiskpartDirectAsync(scriptPath, ct)
                : await RunDiskpartElevatedAsync(scriptPath, outputPath, ct);
            LogWrapper.Info("[Ayakaleaf] diskpart 压缩输出：" + output);
            return (true, output);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            return (false, "用户在 UAC 弹窗中取消了管理员授权：" + ex.Message);
        }
        catch (Exception ex)
        {
            return (false, ex.Message);
        }
        finally
        {
            try { File.Delete(scriptPath); } catch { /* 临时文件清理失败可忽略 */ }
            try { File.Delete(outputPath); } catch { /* 临时文件清理失败可忽略 */ }
        }
    }

    /// <summary>启动器已提权：直接运行 diskpart 并收集输出。</summary>
    private static async Task<string> RunDiskpartDirectAsync(string scriptPath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo("diskpart.exe", $"/s \"{scriptPath}\"")
        {
            UseShellExecute = false,
            CreateNoWindow = true,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
        };
        using var process = Process.Start(psi) ?? throw new Exception("无法启动 diskpart。");
        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(CompactTimeout);
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            TryKill(process);
            throw new Exception($"diskpart 压缩超时（超过 {CompactTimeout.TotalMinutes:F0} 分钟）");
        }
        return (await stdoutTask) + (await stderrTask);
    }

    /// <summary>启动器未提权：经 UAC 以管理员运行 diskpart，输出重定向到临时文件后回读。</summary>
    private static async Task<string> RunDiskpartElevatedAsync(string scriptPath, string outputPath, CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = $"/c diskpart /s \"{scriptPath}\" > \"{outputPath}\" 2>&1",
            UseShellExecute = true,
            Verb = "runas",
            WindowStyle = ProcessWindowStyle.Hidden,
        };
        using var process = Process.Start(psi) ?? throw new Exception("无法启动提权进程。");
        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(CompactTimeout);
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            TryKill(process);
            return $"diskpart 压缩超时（超过 {CompactTimeout.TotalMinutes:F0} 分钟）。";
        }
        try
        {
            return File.Exists(outputPath) ? await File.ReadAllTextAsync(outputPath, ct) : "";
        }
        catch
        {
            return "";
        }
    }

    private static void TryKill(Process process)
    {
        try
        {
            if (!process.HasExited)
                process.Kill();
        }
        catch
        {
            // 提权子进程可能无法结束：diskpart 继续后台执行完毕后自行退出
        }
    }

    private static long TotalSize(IEnumerable<string> files) =>
        files.Sum(f =>
        {
            try { return new FileInfo(f).Length; }
            catch { return 0L; }
        });
}
