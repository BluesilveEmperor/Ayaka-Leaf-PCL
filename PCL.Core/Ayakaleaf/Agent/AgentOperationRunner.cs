using System;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Logging;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>
/// 后台服务操作（启动 / 停止 / 部署）的执行状态跟踪。
/// MCP 工具调用立即返回并转入后台执行，agent 轮询 <c>ayakaleaf_status</c> 获取进度，
/// 从而不被客户端的默认 MCP 超时（如 DevEco Code 5 秒）中断。
/// </summary>
public static class AgentOperationRunner
{
    private static readonly SemaphoreSlim Gate = new(1, 1);
    private static readonly object Sync = new();

    private static string _state = "idle"; // idle | running | succeeded | failed
    private static string _title = "";
    private static string _progress = "";
    private static string _error = "";

    /// <summary>当前状态快照（线程安全，供工具与界面读取）。</summary>
    public static (string State, string Title, string Progress, string Error) Snapshot()
    {
        lock (Sync)
            return (_state, _title, _progress, _error);
    }

    /// <summary>
    /// 尝试开始一次后台操作：已有操作在执行时返回 false（不排队）。
    /// </summary>
    public static bool TryStart(string title, Func<Action<string>, Task> action)
    {
        if (!Gate.Wait(0)) return false;
        lock (Sync)
        {
            _state = "running";
            _title = title;
            _progress = "";
            _error = "";
        }
        _ = Task.Run(async () =>
        {
            try
            {
                await action(p =>
                {
                    lock (Sync) _progress = p;
                }).ConfigureAwait(false);
                lock (Sync) _state = "succeeded";
            }
            catch (Exception ex)
            {
                lock (Sync)
                {
                    _state = "failed";
                    _error = ex.Message;
                }
                LogWrapper.Warn(ex, $"[Ayakaleaf] 后台操作失败：{title}");
            }
            finally
            {
                Gate.Release();
            }
        });
        return true;
    }

    /// <summary>
    /// 等待当前后台操作结束（最多 <paramref name="timeout"/>）。无操作在跑时立即返回。
    /// </summary>
    public static async Task WaitAsync(TimeSpan timeout, CancellationToken ct = default)
    {
        var deadline = DateTime.UtcNow + timeout;
        while (DateTime.UtcNow < deadline)
        {
            ct.ThrowIfCancellationRequested();
            var (state, _, _, _) = Snapshot();
            if (state != "running") return;
            await Task.Delay(500, ct).ConfigureAwait(false);
        }
    }
}
