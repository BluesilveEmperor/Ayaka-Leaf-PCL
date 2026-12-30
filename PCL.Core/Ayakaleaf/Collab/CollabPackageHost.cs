using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Logging;

namespace PCL.Core.Ayakaleaf.Collab;

/// <summary>房主会话的私有双向管道。浏览器只能通过 Web 的登录、CSRF 和项目授权中间件访问。</summary>
internal sealed class CollabPackageHost(string owner, Func<string, bool> online, Action<string>? guestLogin = null)
{
    private const int PageSize = 15;
    private readonly SemaphoreSlim _writer = new(1, 1);
    private readonly SemaphoreSlim _busy = new(1, 1);
    private static readonly object AuditLock = new();
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);
    private TexPackageInfo[]? _remote;
    private DateTime _expires;
    internal static string LogPath => Path.Combine(AppContext.BaseDirectory, "data", "ayakaleaf", "collab-packages.log");

    internal record Request(string Action, string Name, string Scope, string Query, int Page,
        string UserId, string Email, string ProjectId, string Project, string Owner, bool Allowed);
    private record Frame(Guid Id, Request Request);
    internal record Reply(bool Ok, string Message = "", bool Denied = false, int Total = 0, int Page = 1,
        int Pages = 1, object? Items = null);

    internal async Task RunAsync(Action<bool> setReady, CancellationToken ct)
    {
        using var child = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = WslcInterop.FindExe() ?? throw new IOException("未找到 wslc.exe"),
                Arguments = $"exec -i {AyakaleafService.OverleafContainer} node /overleaf/services/web/app/src/ayaka-packages.cjs",
                UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardInputEncoding = new UTF8Encoding(false), StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            }
        };
        try
        {
            child.Start();
            ChildProcessJob.Assign(child);
            var errors = child.StandardError.ReadToEndAsync();
            var stdin = child.StandardInput;
            stdin.AutoFlush = true;
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
            timeout.CancelAfter(TimeSpan.FromSeconds(15));
            if (await child.StandardOutput.ReadLineAsync(timeout.Token) != "ready")
                throw new IOException("房主宏包通道未就绪：" + await errors.WaitAsync(timeout.Token));
            setReady(true);
            while (await child.StandardOutput.ReadLineAsync(ct) is { } line)
            {
                Frame? frame;
                try { frame = JsonSerializer.Deserialize<Frame>(line, Json); }
                catch (JsonException) { continue; }
                if (frame?.Request != null) _ = RespondAsync(stdin, frame, ct);
            }
        }
        finally
        {
            setReady(false);
            try
            {
                child.StandardInput.Close();
                if (!child.WaitForExit(1500)) child.Kill(true);
            }
            catch (InvalidOperationException) { }
        }
    }

    private async Task RespondAsync(StreamWriter writer, Frame frame, CancellationToken ct)
    {
        try
        {
            var result = await HandleAsync(frame.Id, frame.Request, ct).ConfigureAwait(false);
            var line = JsonSerializer.Serialize(new { frame.Id, result }, Json);
            await _writer.WaitAsync(ct).ConfigureAwait(false);
            try { await writer.WriteLineAsync(line).ConfigureAwait(false); }
            finally { _writer.Release(); }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            LogWrapper.Warn(ex, "Collab", "宏包管理响应失败");
        }
        catch (Exception) when (ct.IsCancellationRequested) { }
    }

    private static void Audit(Guid id, Request r, string status, string detail)
    {
        static string Field(string? s) => Regex.Replace(s ?? "", @"[\p{C}\p{Zl}\p{Zp}]", " ");
        var verb = r.Action switch { "list" => "查询", "install" => "安装", "remove" => "卸载", _ => "拒绝" };
        var target = r.Action == "list" ? $"{r.Scope} {r.Query} 第{r.Page}页" : r.Name;
        var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss zzz}  {id:N}  {Field(r.Email)} ({Field(r.UserId)})  " +
                   $"{Field(r.Project)} ({Field(r.ProjectId)})  {verb} {Field(target)}  {status}  {Field(detail)}";
        lock (AuditLock)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(LogPath)!);
            File.AppendAllText(LogPath, line + Environment.NewLine, new UTF8Encoding(false));
        }
    }

    internal async Task<Reply> HandleAsync(Guid id, Request r, CancellationToken ct)
    {
        bool write = r.Action is "install" or "remove";
        try
        {
            ct.ThrowIfCancellationRequested();
            if (r.Action == "guest-login")
            {
                if (string.IsNullOrEmpty(r.Email) ||
                    !Regex.IsMatch(r.Email, @"\A[a-z0-9._-]{1,32}\.[0-9a-f]{4}@collab\.ayaka\.local\z"))
                    return new(false, Denied: true);
                guestLogin?.Invoke(r.Email);
                return new(true);
            }
            if (!r.Allowed || string.IsNullOrEmpty(owner) || !string.Equals(owner, r.Owner, StringComparison.OrdinalIgnoreCase) ||
                !Regex.IsMatch(r.Email, @"\A[a-z0-9._-]{1,32}\.[0-9a-f]{4}@collab\.ayaka\.local\z") ||
                !Regex.IsMatch(r.ProjectId, @"\A[0-9a-f]{24}\z") || !Regex.IsMatch(r.UserId, @"\A[0-9a-f]{24}\z") ||
                !online(r.Email))
            {
                if (write) Audit(id, r, "拒绝", "未通过房主、协作成员或编辑权限检查");
                return new(false, "无权管理此项目的宏包。", true);
            }
            if (r.Action == "check") return new(true);
            if (!write && r.Action != "list") return new(false, "不支持的操作。");
            if (!_busy.Wait(0))
            {
                if (write) Audit(id, r, "拒绝", "已有宏包任务正在执行");
                return new(false, "房主正在处理其他宏包任务，请稍后重试。");
            }
            try
            {
                if (write) Audit(id, r, "开始", "");
                Reply reply;
                try
                {
                    reply = write ? await ChangeAsync(r, ct) : await ListAsync(r, ct);
                }
                catch (Exception ex)
                {
                    LogWrapper.Warn(ex, "Collab", "协作宏包操作失败");
                    reply = new(false, ex is InvalidOperationException ? ex.Message : "房主端操作失败，请联系房主查看日志。");
                }
                Audit(id, r, reply.Ok ? "成功" : "失败", reply.Ok && !write ? $"共 {reply.Total} 项" : reply.Message);
                return reply;
            }
            finally { _busy.Release(); }
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "Collab", "无法处理或记录协作宏包请求");
            return new(false, "房主无法记录操作，请联系房主并刷新核对状态。");
        }
    }

    private async Task<Reply> ListAsync(Request r, CancellationToken ct)
    {
        if (r.Scope is not ("installed" or "available" or "all") || r.Page is < 1 or > 10000 || r.Query.Length > 100)
            return new(false, "查询条件无效。");
        var local = await PackageManagerService.ReadDatabaseAsync(false, ct);
        var items = local.AsEnumerable();
        if (r.Scope != "installed")
        {
            if (_remote == null || DateTime.UtcNow >= _expires)
            {
                _remote = (await PackageManagerService.ReadDatabaseAsync(true, ct)).ToArray();
                _expires = DateTime.UtcNow.AddMinutes(10);
            }
            var available = _remote.ExceptBy(local.Select(p => p.Name), p => p.Name, StringComparer.OrdinalIgnoreCase);
            items = r.Scope == "all" ? local.Concat(available) : available;
        }
        var list = PackageManagerService.Filter(items, r.Query);
        int pages = Math.Max(1, (list.Count + PageSize - 1) / PageSize);
        int page = Math.Min(r.Page, pages);
        var rows = list.Skip((page - 1) * PageSize).Take(PageSize).Select(p => new
        {
            p.Name, p.Installed, p.Protection,
            description = p.ShortDesc.Length > 0 ? p.ShortDesc : string.Join("、", p.Files.Take(2))
        }).ToArray();
        return new(true, Total: list.Count, Page: page, Pages: pages, Items: rows);
    }

    private async Task<Reply> ChangeAsync(Request r, CancellationToken ct)
    {
        if (r.Name.Length > 128 || !Regex.IsMatch(r.Name, @"\A[A-Za-z0-9][A-Za-z0-9_+-]*\z"))
            return new(false, "宏包名无效。");
        if (r.Action == "install" && (_remote == null || DateTime.UtcNow >= _expires || !_remote.Any(p => p.Name == r.Name)))
            return new(false, "请先刷新可安装列表并选择有效的宏包。");
        // 不排队。已经开始的 tlmgr 事务即使队友断开也要完成状态复查和房主审计。
        ct.ThrowIfCancellationRequested();
        var result = r.Action == "install"
            ? await PackageManagerService.InstallAsync([r.Name])
            : await PackageManagerService.RemoveAsync(r.Name);
        return new(result.Success, result.Output);
    }
}
