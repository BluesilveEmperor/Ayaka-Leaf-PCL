using System;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.Logging;
using PCL.Core.Users;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>
/// Overleaf 个人访问令牌（Personal Access Token）服务。
/// <para>
/// Overleaf 自带的 MCP 服务（<c>POST /project/:project_id/mcp</c>）与 git 访问
/// 都要求 <c>Authorization: Bearer olp_…</c>，令牌 scope 为 <c>git_bridge</c>、有效期 1 年，
/// 服务端只保存哈希、明文仅创建时返回一次（镜像内实证：oauth2-server 模块
/// <c>OAuthPersonalAccessTokenManager.createToken</c> + <c>OAuthPersonalAccessTokenRouter</c>）。
/// </para>
/// <para>
/// 启动器用当前本地用户的 Overleaf 会话（与工作台同一账号体系）调用
/// <c>POST /oauth/personal-access-tokens</c> 自动签发，并把明文持久化到
/// <see cref="AyakaleafConfigGroup.OverleafPat"/>，供设置页生成客户端配置与 git 使用。
/// </para>
/// </summary>
public static partial class AyakaleafPatService
{
    /// <summary>PAT 明文形态：<c>olp_</c> + 36 位字母数字（镜像内实证）。</summary>
    [GeneratedRegex("^olp_[A-Za-z0-9]{36}$")]
    private static partial Regex PatFormatRegex();

    /// <summary>会话页 CSRF 令牌（<c>&lt;meta name="ol-csrfToken" content="…"&gt;</c>）。</summary>
    [GeneratedRegex("ol-csrfToken\" content=\"([^\"]+)\"")]
    private static partial Regex CsrfRegex();

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler
        {
            UseProxy = false,      // 本地服务，绝不能走系统代理
            UseCookies = false,    // 会话 Cookie 按请求手动附加
            AllowAutoRedirect = false, // 会话失效时的 /login 跳转按失败处理
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };
    }

    /// <summary>
    /// 取可用的 PAT：优先复用已保存且校验通过的令牌，否则经会话签发并持久化。
    /// </summary>
    /// <exception cref="AyakaleafPatException">服务未运行、登录失败或签发被拒（消息可直接展示）。</exception>
    public static async Task<string> GetOrCreateTokenAsync(CancellationToken ct = default)
    {
        var saved = (Config.Ayakaleaf.OverleafPat ?? "").Trim();
        if (PatFormatRegex().IsMatch(saved) && await ValidateAsync(saved, ct).ConfigureAwait(false))
            return saved;

        var token = await CreateAsync(ct).ConfigureAwait(false);
        Config.Ayakaleaf.OverleafPat = token;
        LogWrapper.Info("[Ayakaleaf] 已签发 Overleaf 个人访问令牌（供 MCP / git 使用）");
        return token;
    }

    /// <summary>
    /// 校验 PAT 是否有效（<c>GET /oauth/token/info</c>，200 且 scope 含 git_bridge）。
    /// 服务不可达时返回 false，不抛异常。
    /// </summary>
    public static async Task<bool> ValidateAsync(string token, CancellationToken ct = default)
    {
        if (!PatFormatRegex().IsMatch(token ?? "")) return false;
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get, AyakaleafService.BaseUrl + "/oauth/token/info");
            request.Headers.TryAddWithoutValidation("Authorization", "Bearer " + token);
            request.Headers.TryAddWithoutValidation("Accept", "application/json");
            using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return false;
            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty("scope", out var scope) &&
                   (scope.GetString() ?? "").Contains("git_bridge", StringComparison.Ordinal);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 清除已保存的 PAT（设置页重置）。服务端令牌本身不删除，
    /// 用户可在 Overleaf「账号设置 → Git 集成」中自行撤销。
    /// </summary>
    public static void ClearStoredToken() => Config.Ayakaleaf.OverleafPat = "";

    /// <summary>经当前本地用户的 Overleaf 会话签发新 PAT。</summary>
    private static async Task<string> CreateAsync(CancellationToken ct)
    {
        string sid;
        try
        {
            var userName = LocalUserSession.Instance.Current?.UserName ?? string.Empty;
            var account = await AyakaleafAccountService.GetOrCreateAccountAsync(userName).ConfigureAwait(false);
            sid = await AyakaleafAccountService.LoginWithRecoveryAsync(account).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            throw new AyakaleafPatException("登录 Overleaf 账号失败，请确认服务已启动：" + ex.Message);
        }

        var csrf = await GetSessionCsrfAsync(sid, ct).ConfigureAwait(false);
        if (csrf is null)
            throw new AyakaleafPatException("获取会话令牌失败：服务未就绪或会话已失效，请重启服务后重试。");

        using var request = new HttpRequestMessage(
            HttpMethod.Post, AyakaleafService.BaseUrl + "/oauth/personal-access-tokens");
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
        request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        request.Content = new StringContent("{}", Encoding.UTF8, "application/json");

        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (response.StatusCode == HttpStatusCode.BadRequest &&
            body.Contains("limit", StringComparison.OrdinalIgnoreCase))
        {
            throw new AyakaleafPatException(
                "个人访问令牌数量已达上限（10 个）。请在 Overleaf「账号设置 → Git 集成」中删除旧令牌后重试。");
        }
        if (!response.IsSuccessStatusCode)
            throw new AyakaleafPatException($"签发个人访问令牌失败：服务端返回 HTTP {(int)response.StatusCode}。");

        try
        {
            using var doc = JsonDocument.Parse(body);
            var token = doc.RootElement.TryGetProperty("accessToken", out var node) ? node.GetString() : null;
            if (token is not null && PatFormatRegex().IsMatch(token))
                return token;
        }
        catch (JsonException)
        {
            // 落到下方统一错误
        }
        throw new AyakaleafPatException("签发个人访问令牌失败：服务端返回内容无法识别。");
    }

    /// <summary>取会话 CSRF 令牌（GET /user/settings 解析 ol-csrfToken；失败返回 null）。</summary>
    private static async Task<string?> GetSessionCsrfAsync(string sid, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, AyakaleafService.BaseUrl + "/user/settings");
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
        request.Headers.TryAddWithoutValidation("Accept", "text/html");
        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var match = CsrfRegex().Match(body);
        return match.Success ? match.Groups[1].Value : null;
    }
}

/// <summary>PAT 流程失败（消息可直接展示给用户）。</summary>
public sealed class AyakaleafPatException : Exception
{
    public AyakaleafPatException(string message) : base(message)
    {
    }
}
