using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Ayakaleaf.Agent;
using PCL.Core.App;
using PCL.Core.Logging;

namespace PCL.Core.Ayakaleaf;

/// <summary>
/// 本机浏览器免登录跳板：把启动器已持有的 Overleaf 会话（<c>overleaf.sid</c>）
/// 经一次性令牌注入系统默认浏览器，实现「在浏览器中打开」即已登录。
///
/// 原理：Cookie 不区分端口、但区分主机。跳板监听 <c>http://localhost:&lt;port&gt;</c>
/// （与站点同在 localhost 域），验证一次性令牌后以 302 跳转站点并
/// <c>Set-Cookie: overleaf.sid=…; Max-Age=2592000</c>（host-only、30 天持久），
/// 浏览器随即对 <c>localhost:8080</c>（及多语言端口）自动携带会话，免登录直达。
/// 服务端会话过期后再点一次入口即无感恢复，用户全程不接触凭据。
/// </summary>
public static class AyakaleafBrowserLoginService
{
    /// <summary>跳板默认监听端口（与站点 8080 / MCP 8090 / 本地用户 API 8730 错开）。</summary>
    private const int DefaultPort = 8731;

    /// <summary>默认端口被占用时向后探测的端口数。</summary>
    private const int PortProbeCount = 10;

    /// <summary>一次性登录令牌的有效期：签发到浏览器完成跳转的窗口。</summary>
    private static readonly TimeSpan TokenTtl = TimeSpan.FromSeconds(60);

    /// <summary>浏览器侧会话 Cookie 的持久时长（30 天，浏览器重启后仍保持登录）。</summary>
    private static readonly TimeSpan CookieMaxAge = TimeSpan.FromSeconds(30 * 24 * 60 * 60);

    /// <summary>会话 Cookie 名（与 Overleaf 服务端一致）。</summary>
    private const string SessionCookieName = "overleaf.sid";

    /// <summary>待消费的一次性令牌：单次使用，验证即移除。</summary>
    private sealed record PendingToken(string Sid, DateTime ExpiresUtc);

    private static readonly ConcurrentDictionary<string, PendingToken> Tokens = new(StringComparer.Ordinal);

    private static readonly object StartGate = new();
    private static HttpListener? _listener;
    private static CancellationTokenSource? _cts;
    private static Task? _loop;
    private static int _port;

    /// <summary>
    /// 在系统默认浏览器中打开 Ayakaleaf 站点并自动登录。
    /// 验证共享会话可访问项目列表，失效时重新登录一次，
    /// 签发一次性令牌后经本机跳板注入 Cookie。
    /// </summary>
    /// <param name="ct">取消令牌（仅作用于会话获取阶段）。</param>
    /// <exception cref="AyakaleafAccountException">开户或登录失败（消息可直接展示）。</exception>
    /// <exception cref="InvalidOperationException">服务未运行或浏览器无法打开。</exception>
    public static async Task OpenInBrowserAsync(CancellationToken ct = default)
    {
        await EnsureBrowserFeaturesAsync().ConfigureAwait(false);
        // 2) 跳板监听（幂等；端口被占时自动向后探测）
        EnsureStarted();

        // 启动器刚重启而服务仍在运行时 TlsAvailable 尚未探测：补一次 https 探活，
        // 决定跳板 302 的目标（https 优先，防网络层下载嗅探；不可达回落 http）
        if (!AyakaleafService.TlsAvailable)
            await AyakaleafService.RefreshTlsAvailabilityAsync().ConfigureAwait(false);

        var sid = await OverleafProjectContentService.GetNavigationSessionAsync(ct).ConfigureAwait(false);
        var token = IssueToken(sid);
        // 不把会话写入地址栏或日志。
        var url = $"http://localhost:{_port}/browser-login?token={token}";
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            Tokens.TryRemove(token, out _);
            throw new InvalidOperationException("无法打开系统默认浏览器，请检查默认浏览器设置。", ex);
        }
        LogWrapper.Info($"[Ayakaleaf] 已在系统浏览器中打开站点（跳板端口 {_port}）");
    }

    public static async Task EnsureBrowserFeaturesAsync()
    {
        // 更新启动器时容器可能一直在运行。补齐浏览器画廊后再签发短时登录令牌。
        try
        {
            await BrowserGalleryService.EnsureAsync(
                message => LogWrapper.Warn("[Ayakaleaf] " + message), starting: false).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "[Ayakaleaf] 更新浏览器画廊失败，继续打开站点");
        }
    }

    /// <summary>确保跳板监听已启动（幂等）。默认端口被占用时依次向后探测最多 10 个端口。</summary>
    private static void EnsureStarted()
    {
        lock (StartGate)
        {
            if (_listener is not null) return;
            for (var port = DefaultPort; port < DefaultPort + PortProbeCount; port++)
            {
                var listener = new HttpListener();
                listener.Prefixes.Add($"http://localhost:{port}/");
                try
                {
                    listener.Start();
                }
                catch (HttpListenerException)
                {
                    continue;
                }
                catch (ObjectDisposedException)
                {
                    continue;
                }

                _listener = listener;
                _port = port;
                _cts = new CancellationTokenSource();
                _loop = Task.Run(() => _AcceptLoopAsync(listener, _cts.Token));
                LogWrapper.Info($"[Ayakaleaf] 浏览器免登录跳板已启动：http://localhost:{port}/");
                return;
            }
            throw new InvalidOperationException(
                $"浏览器免登录跳板启动失败：端口 {DefaultPort}~{DefaultPort + PortProbeCount - 1} 均被占用");
        }
    }

    private static async Task _AcceptLoopAsync(HttpListener listener, CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            HttpListenerContext context;
            try
            {
                context = await listener.GetContextAsync().ConfigureAwait(false);
            }
            catch (HttpListenerException)
            {
                break;
            }
            catch (ObjectDisposedException)
            {
                break;
            }
            _ = Task.Run(() => _HandleAsync(context), CancellationToken.None);
        }
    }

    private static void _HandleAsync(HttpListenerContext context)
    {
        try
        {
            var path = context.Request.Url?.AbsolutePath.TrimEnd('/') ?? string.Empty;
            if (path != "/browser-login" || context.Request.HttpMethod != "GET")
            {
                _WriteText(context, 404, "Not Found");
                return;
            }

            // 双重校验之一：仅接受本机回环请求（localhost 前缀本身也挡住了局域网 Host）
            if (!_IsLocalRequest(context.Request))
            {
                _WriteText(context, 403, "Forbidden");
                return;
            }

            // 校验之二：一次性令牌（验证即消费，过期与伪造同样拒绝）
            var token = context.Request.QueryString["token"] ?? string.Empty;
            PendingToken? pending = null;
            if (token.Length > 0 && Tokens.TryRemove(token, out var entry))
                pending = entry;
            if (pending is null || pending.ExpiresUtc < DateTime.UtcNow)
            {
                _WriteHtml(context, 403,
                    "登录链接已过期或已使用，请回到启动器重新点击「在浏览器中打开」。");
                return;
            }

            // 通过：注入 30 天持久会话 Cookie（host-only，对 localhost 全端口生效）并跳转站点；
            // 跳转目标按界面语言取浏览器入口（https 优先，防 IDM 等工具 WFP 驱动网络层嗅探）
            context.Response.AddHeader("Cache-Control", "no-store");
            context.Response.AddHeader("Referrer-Policy", "no-referrer");
            context.Response.AddHeader("Set-Cookie",
                $"{SessionCookieName}={pending.Sid}; Path=/; HttpOnly; SameSite=Lax; Max-Age={(long)CookieMaxAge.TotalSeconds}");
            context.Response.Redirect(AyakaleafService.BrowserUrlForLanguage(Config.Ayakaleaf.InterfaceLanguage) + "/project");
            context.Response.Close();
        }
        catch (Exception ex)
        {
            // 单个请求处理失败不影响跳板后续请求；不记录令牌与会话内容
            LogWrapper.Warn(ex, "[Ayakaleaf] 浏览器免登录跳板处理请求失败");
            try
            {
                _WriteText(context, 500, "Internal Server Error");
            }
            catch
            {
                // 响应已关闭等：忽略
            }
        }
    }

    /// <summary>签发一次性登录令牌，并把待消费令牌（含会话与过期时间）放入内存表；
    /// 顺带清扫已过期令牌，防止长期驻留。</summary>
    private static string IssueToken(string sid)
    {
        var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        var now = DateTime.UtcNow;
        foreach (var (key, entry) in Tokens)
        {
            if (entry.ExpiresUtc < now)
                Tokens.TryRemove(key, out _);
        }
        Tokens[token] = new PendingToken(sid, now + TokenTtl);
        return token;
    }

    private static bool _IsLocalRequest(HttpListenerRequest request)
    {
        var remote = request.RemoteEndPoint?.Address;
        if (remote is null) return false;
        return IPAddress.IsLoopback(remote) || remote.Equals(IPAddress.IPv6Loopback);
    }

    private static void _WriteText(HttpListenerContext context, int status, string text)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        context.Response.StatusCode = status;
        context.Response.ContentType = "text/plain; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes);
        context.Response.Close();
    }

    private static void _WriteHtml(HttpListenerContext context, int status, string message)
    {
        var html = $"<!DOCTYPE html><html lang=\"zh\"><head><meta charset=\"utf-8\">" +
            $"<title>Ayakaleaf</title></head><body style=\"font-family:system-ui;padding:3em;\">" +
            $"{message}</body></html>";
        var bytes = Encoding.UTF8.GetBytes(html);
        context.Response.StatusCode = status;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength64 = bytes.Length;
        context.Response.OutputStream.Write(bytes);
        context.Response.Close();
    }
}
