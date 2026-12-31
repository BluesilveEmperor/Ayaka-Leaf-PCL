using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Users;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>项目文件树（路径为剥除根目录名前缀的 <c>/</c> 分隔相对路径，与项目 zip 实体路径一致）。</summary>
public sealed class ProjectTree
{
    /// <summary>项目根目录 ID（新建文件上传的 <c>folder_id</c>）。</summary>
    public string RootFolderId { get; init; } = "";

    /// <summary>文本文档相对路径 → 文档 ID（可经 doc-updater setDoc 更新）。</summary>
    public IReadOnlyDictionary<string, string> Docs { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    /// <summary>二进制文件相对路径 → 文件 ID（仅上传新建，不可替换）。</summary>
    public IReadOnlyDictionary<string, string> Files { get; init; } =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
}

/// <summary>编译响应 <c>outputFiles[]</c> 元素。</summary>
/// <param name="Path">产物路径（站点内路径）。</param>
/// <param name="Url">产物下载地址（站点相对路径）。</param>
/// <param name="Type">产物类型（pdf / log / …）。</param>
/// <param name="Build">产物所属编译构建 ID（服务端 <c>outputFiles[].build</c>，模板发布时回传；可能为空）。</param>
public sealed record CompileOutputFile(string Path, string Url, string Type, string? Build = null);

/// <summary>一次编译的强类型结果。</summary>
public sealed class CompileResult
{
    /// <summary>编译状态（success / failure / …）。</summary>
    public string Status { get; init; } = "";

    /// <summary>产物清单（成功时含 output.pdf / output.log，失败时可能为空或仅日志）。</summary>
    public IReadOnlyList<CompileOutputFile> OutputFiles { get; init; } = Array.Empty<CompileOutputFile>();

    /// <summary>CLSI 编译服务器 ID（可能为空）。</summary>
    public string? ClsiServerId { get; init; }

    /// <summary>校验问题原始 JSON（可能为空）。</summary>
    public string? ValidationProblems { get; init; }

    /// <summary>编译是否成功（仅比较 status 是否为 success）。</summary>
    public bool IsSuccess => string.Equals(Status, "success", StringComparison.OrdinalIgnoreCase);
}

/// <summary>
/// Overleaf 项目内容共享服务（MCP 与本地文件夹同步共用）。
/// <para>
/// 承载全部已实证通道原语：mongo 只读树遍历（rootFolder 单元素数组修正）、doc-updater 读/写、
/// 上传新建、会话 + CSRF、项目 zip 下载（含 20s 短时缓存回退）、Web 编译接口与产物取回，
/// 以及项目归属校验与服务离线指引（FR-011）。
/// </para>
/// <para>
/// 所有原语失败时抛出 <see cref="InvalidOperationException"/>（消息可直接展示）；
/// 服务未运行时统一抛出携带启动指引的 <see cref="ServiceOfflineGuidance"/>。
/// </para>
/// </summary>
public static partial class OverleafProjectContentService
{
    /// <summary>服务未运行时的统一可执行指引（FR-011）。</summary>
    public const string ServiceOfflineGuidance =
        "Ayakaleaf 服务未在运行。请先启动服务后再重试：\n" +
        "1) 在启动器「服务」页点击「启动 Ayakaleaf」按钮，或调用 MCP 工具 ayakaleaf_start；\n" +
        "2) 等待状态变为「运行中」（可用 ayakaleaf_status 查看进度）；\n" +
        "3) 返回后重新调用当前操作。";

    /// <summary>容器内 doc-updater 端口（写负载中转与 curl 通道，与 FolderSync 同款）。</summary>
    private const string DocUpdaterBase = "http://127.0.0.1:3003";

    // 仅用于历史归属，与 export-permissions.cjs 中的虚拟作者一致，无登录账号或项目权限。
    private const string McpHistoryAuthor = "0000000000006179616b616d";

    /// <summary>容器侧临时负载目录。</summary>
    private const string ContainerWorkDir = "/tmp/ayaka-sync";

    /// <summary>zip 原始数据缓存 TTL。</summary>
    private static readonly TimeSpan ZipCacheTtl = TimeSpan.FromSeconds(20);

    /// <summary>zip 原始数据缓存容量上限。</summary>
    private const int ZipCacheCapacity = 8;
    private const int ZipCacheBytes = 32 * 1024 * 1024;
    private static long _zipGeneration;

    /// <summary>编译等长请求的 HTTP 超时（秒）。</summary>
    private const int HttpTimeoutSeconds = 180;

    /// <summary>项目 ObjectId 校验。</summary>
    [GeneratedRegex(@"^[0-9a-fA-F]{24}$")]
    private static partial Regex ProjectIdRegex();

    private static readonly HttpClient Http = CreateClient();

    private static readonly object ZipCacheGate = new();
    private static readonly Dictionary<string, ZipCacheEntry> ZipCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 进程内会话缓存：Overleaf 的 /login 限流为「每邮箱 10 次 / 120 秒」，
    /// 每次操作都重新登录会触发 429，必须复用同一个 overleaf.sid。
    /// </summary>
    private static readonly SemaphoreSlim LoginGate = new(1, 1);
    private static readonly object SessionGate = new();
    private static string? _cachedSid;
    private static string? _cachedSidUser;

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler
        {
            UseProxy = false,          // 本地服务，绝不能走系统代理
            UseCookies = false,        // 会话 Cookie 按请求手动附加
            AllowAutoRedirect = false, // 会话失效时的 /login 跳转按失败处理
        };
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(HttpTimeoutSeconds) };
    }

    private sealed record ZipCacheEntry(DateTime CachedUtc, string User, byte[] Bytes);

    // ==================== 离线语义（T009） ====================

    /// <summary>服务栈（overleaf 容器）是否正在运行。</summary>
    public static Task<bool> IsServiceRunningAsync(CancellationToken ct = default) =>
        AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer);

    private static async Task EnsureServiceRunningAsync()
    {
        if (!await IsServiceRunningAsync().ConfigureAwait(false))
            throw new InvalidOperationException(ServiceOfflineGuidance);
    }

    // ==================== 归属校验（T008） ====================

    /// <summary>
    /// 校验目标项目归属于当前本地用户（本人拥有或协作）；越权/不存在一律拒绝。
    /// 服务未运行时抛出可展示异常（含启动指引）。
    /// </summary>
    /// <returns>匹配到的项目摘要。</returns>
    /// <exception cref="InvalidOperationException">标识非法 / 服务未运行 / 项目不属于当前用户。</exception>
    public static async Task<OverleafProjectInfo> EnsureProjectAccessAsync(
        string projectId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(projectId) || !ProjectIdRegex().IsMatch(projectId))
            throw new InvalidOperationException("project_id 必须是 24 位十六进制项目标识（可从 overleaf_context 获取）。");

        List<OverleafProjectInfo> projects;
        try
        {
            projects = await OverleafProjectCatalog.QueryAsync(projectId, ct).ConfigureAwait(false);
        }
        catch (InvalidOperationException)
        {
            // 服务未运行等：附带统一启动指引，便于 Agent 直接据以操作
            if (!await IsServiceRunningAsync(ct).ConfigureAwait(false))
                throw new InvalidOperationException(ServiceOfflineGuidance);
            throw;
        }

        var match = projects.FirstOrDefault(p => string.Equals(p.Id, projectId, StringComparison.OrdinalIgnoreCase));
        if (match is null)
            throw new InvalidOperationException(
                $"项目 {projectId} 不属于当前本地用户或不存在，已拒绝访问（仅可操作本人拥有或协作的项目）。");
        return match;
    }

    // ==================== 文件树（T003） ====================

    /// <summary>
    /// 经 mongo 容器只读遍历项目文件树。
    /// 从 <c>rootFolder[0]</c> 递归（rootFolder 为单元素数组），路径剥除根目录名前缀，
    /// 输出行协议：<c>ROOT\t&lt;id&gt;</c> / <c>DOC\t&lt;目录&gt;\t&lt;名称&gt;\t&lt;docId&gt;</c> /
    /// <c>FILE\t&lt;目录&gt;\t&lt;名称&gt;\t&lt;fileId&gt;</c>。
    /// </summary>
    /// <returns>文件树；项目不存在时返回 null。</returns>
    /// <exception cref="InvalidOperationException">服务未运行或查询通道失败。</exception>
    public static async Task<ProjectTree?> GetProjectTreeAsync(string projectId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(projectId) || !ProjectIdRegex().IsMatch(projectId))
            throw new InvalidOperationException("project_id 必须是 24 位十六进制项目标识。");
        await EnsureServiceRunningAsync().ConfigureAwait(false);

        // 单行 JS、内层只用单引号（wslc 命令行约定，与 FolderSync/项目目录查询同款）。
        // rootFolder 实测为单元素数组，需取 [0] 再遍历；路径以相对目录（不含根目录名）拼接。
        var walkJs =
            "var p=db.getSiblingDB('sharelatex').projects.findOne({_id:ObjectId('" + projectId + "')},{rootFolder:1});" +
            "if(!p){print('ERR_NOT_FOUND')}else{" +
            "var root=Array.isArray(p.rootFolder)?p.rootFolder[0]:p.rootFolder;" +
            "if(!root){print('ERR_NOT_FOUND')}else{" +
            "print('ROOT\\t'+root._id.toString());" +
            "(function walk(f,pre){" +
            "(f.docs||[]).forEach(function(d){print('DOC\\t'+pre+'\\t'+(d.name||'')+'\\t'+d._id.toString())});" +
            "(f.fileRefs||[]).forEach(function(x){print('FILE\\t'+pre+'\\t'+(x.name||'')+'\\t'+x._id.toString())});" +
            "(f.folders||[]).forEach(function(g){walk(g,pre+(g.name||'')+'/')});" +
            "})(root,'')}}";

        var result = await WslcInterop.RunAsync(
            $"exec {AyakaleafService.MongoContainer} mongosh --quiet --eval \"{walkJs}\"", 60000, ct)
            .ConfigureAwait(false);
        if (!result.IsSuccess)
            throw new InvalidOperationException("查询项目文件树失败：" + result.ErrorText.Trim());

        var rootFolderId = "";
        var docs = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var files = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var rawLine in result.Stdout.Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.Trim();
            if (line.Length == 0) continue;
            var parts = line.Split('\t');
            switch (parts[0])
            {
                case "ERR_NOT_FOUND":
                    return null;
                case "ROOT" when parts.Length >= 2:
                    rootFolderId = parts[1];
                    break;
                case "DOC" when parts.Length >= 4:
                {
                    var path = BuildPath(parts[1], parts[2]);
                    if (path is not null) docs[path] = parts[3];
                    break;
                }
                case "FILE" when parts.Length >= 4:
                {
                    var path = BuildPath(parts[1], parts[2]);
                    if (path is not null) files[path] = parts[3];
                    break;
                }
            }
        }

        if (string.IsNullOrEmpty(rootFolderId))
            throw new InvalidOperationException("项目文件树解析失败（缺少根目录）。");

        return new ProjectTree
        {
            RootFolderId = rootFolderId,
            Docs = docs,
            Files = files,
        };
    }

    /// <summary>相对目录 + 文件名 → 规范化相对路径；非法成分返回 null。</summary>
    private static string? BuildPath(string directory, string name)
    {
        if (string.IsNullOrEmpty(name)) return null;
        var combined = string.IsNullOrEmpty(directory) ? name : directory + "/" + name;
        return NormalizeRelativePath(combined);
    }

    // ==================== 文档读取（T004） ====================

    /// <summary>
    /// 读文本文档全文：容器内 <c>GET :3003/project/:pid/doc/:docId</c>，<c>lines</c> 拼接为全文。
    /// 失败时抛异常，调用方可回退项目 zip 读取。
    /// </summary>
    public static async Task<string> ReadDocAsync(string projectId, string docId, CancellationToken ct = default)
    {
        await EnsureServiceRunningAsync().ConfigureAwait(false);
        var curl = await WslcInterop.RunAsync(
            $"exec {AyakaleafService.OverleafContainer} sh -c " +
            $"\"curl -sS -f {DocUpdaterBase}/project/{projectId}/doc/{docId}\"", 60000, ct)
            .ConfigureAwait(false);
        if (!curl.IsSuccess)
            throw new InvalidOperationException("读取文档失败：" + curl.ErrorText.Trim());
        return ParseDocLines(curl.Stdout);
    }

    // 同步必须通过会话与项目权限检查。旧版 /doc 写接口没有版本前置条件，禁止回退。
    private static async Task<byte[]> SyncResponseAsync(
        string projectId, string user, object payload, CancellationToken ct)
    {
        RequireUser(user);
        var (sid, csrf) = await GetUploadSessionAsync(ct).ConfigureAwait(false);
        RequireUser(user);
        using var request = new HttpRequestMessage(HttpMethod.Post,
            $"{AyakaleafService.BaseUrl}/project/{projectId}/ayaka-sync")
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
        request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");
        using var response = await Http.SendAsync(request, ct).ConfigureAwait(false);
        if (SessionExpired(response)) InvalidateSession(sid);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(response.StatusCode switch
            {
                HttpStatusCode.UnprocessableEntity => "草稿试编译未生成 PDF，请检查主文件和 LaTeX 语法。",
                HttpStatusCode.Conflict => "协作版本已变化或文件已改名，请重新对照。未覆盖线上修改。",
                HttpStatusCode.Forbidden => "项目权限不足，无法同步。请联系房主确认权限。",
                HttpStatusCode.NotFound => "协作同步接口不可用，请用新版启动器重启服务并检查文件是否存在。",
                _ => $"协作同步失败（HTTP {(int)response.StatusCode}）。"
            });
        RequireUser(user);
        return await response.Content.ReadAsByteArrayAsync(ct).ConfigureAwait(false);
    }

    private static async Task<JsonElement> SyncRequestAsync(
        string projectId, string user, object payload, CancellationToken ct)
    {
        using var body = JsonDocument.Parse(await SyncResponseAsync(projectId, user, payload, ct).ConfigureAwait(false));
        return body.RootElement.Clone();
    }

    public static async Task<byte[]> PreviewMergeAsync(SyncBinding binding, SyncReview review, string draft, CancellationToken ct = default)
    {
        if (SyncTextMerge.Unresolved(draft)) throw new InvalidOperationException("请先处理草稿中的冲突标记。");
        var pdf = await SyncResponseAsync(binding.ProjectId, binding.UserName, new
        {
            action = "preview", path = review.Conflict.Path, docId = review.Remote.DocId,
            version = review.Remote.Version, text = draft.Replace("\r\n", "\n")
        }, ct).ConfigureAwait(false);
        if (!pdf.AsSpan().StartsWith("%PDF-"u8)) throw new IOException("试编译没有返回有效 PDF。");
        return pdf;
    }

    internal static async Task<SyncDocument> ReadSyncDocAsync(
        string projectId, string path, string? docId, string user, CancellationToken ct)
    {
        var doc = await SyncRequestAsync(projectId, user, new { action = "read", path, docId }, ct).ConfigureAwait(false);
        RequireUser(user);
        return new SyncDocument(doc.GetProperty("docId").GetString()!, doc.GetProperty("version").GetInt64(),
            doc.GetProperty("text").GetString()!, doc.GetProperty("writable").GetBoolean());
    }

    internal static async Task WriteSyncDocAsync(string projectId, string path, SyncDocument remote,
        string text, bool merge, string user, CancellationToken ct)
    {
        var result = await SyncRequestAsync(projectId, user, new
        {
            action = merge ? "merge" : "push", path, docId = remote.DocId, version = remote.Version, text
        }, ct).ConfigureAwait(false);
        if (!result.GetProperty("ok").GetBoolean()) throw new IOException("没有收到协作写入确认。");
        InvalidateZip(projectId);
    }

    private static string ParseDocLines(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                doc.RootElement.TryGetProperty("lines", out var lines) &&
                lines.ValueKind == JsonValueKind.Array)
            {
                var sb = new StringBuilder();
                var first = true;
                foreach (var line in lines.EnumerateArray())
                {
                    if (!first) sb.Append('\n');
                    sb.Append(line.GetString() ?? "");
                    first = false;
                }
                return sb.ToString();
            }
        }
        catch (JsonException)
        {
            // 落到下方统一错误
        }
        throw new InvalidOperationException("读取文档失败：响应缺少 lines 字段。");
    }

    // ==================== 文档写入 / 新建（T005） ====================

    /// <summary>
    /// 写既有文本文档：doc-updater <c>setDoc</c>（<c>{lines, source}</c>，整文件替换）。
    /// 负载经 <c>wslc cp</c> 送入容器，容器内 curl 提交（与编辑器保存同通道）。
    /// </summary>
    public static async Task WriteDocAsync(
        string projectId, string docId, string content, string source = "ayaka-mcp", CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(docId))
            throw new InvalidOperationException("缺少文档 ID，无法写入。");
        await EnsureServiceRunningAsync().ConfigureAwait(false);

        var lines = (content ?? "").Replace("\r\n", "\n").Split('\n');
        var payload = source == "ayaka-mcp"
            ? JsonSerializer.Serialize(new { lines, source, user_id = McpHistoryAuthor })
            : JsonSerializer.Serialize(new { lines, source });

        var name = Guid.NewGuid().ToString("N");
        var localTemp = Path.Combine(Path.GetTempPath(), "ayaka-sync-" + name + ".json");
        var containerFile = $"{ContainerWorkDir}/{name}.json";
        try
        {
            await File.WriteAllTextAsync(localTemp, payload, ct).ConfigureAwait(false);
            // 确保容器侧中转目录存在（wslc cp 与 docker cp 同语义，不自动创建父目录）
            _ = await WslcInterop.RunAsync(
                $"exec {AyakaleafService.OverleafContainer} mkdir -p {ContainerWorkDir}", 15000, ct)
                .ConfigureAwait(false);
            var copy = await WslcInterop.CopyToContainerAsync(
                AyakaleafService.OverleafContainer, localTemp, containerFile, 120_000, ct).ConfigureAwait(false);
            if (!copy.IsSuccess)
            {
                // 部分 wslc 部署缺少/损坏 cp 子命令（如 3.0.1 的 container cp 路径解析异常）：
                // 退回 exec + base64 文本通道（小负载单条、大负载分段），确保写入仍可用。
                var wrote = await WslcInterop.WriteTextToContainerAsync(
                    AyakaleafService.OverleafContainer, containerFile, payload, 120_000, ct).ConfigureAwait(false);
                if (!wrote)
                    throw new InvalidOperationException("写入负载复制到容器失败：" + copy.ErrorText.Trim());
            }

            var curl = await WslcInterop.RunAsync(
                $"exec {AyakaleafService.OverleafContainer} sh -c " +
                "\"curl -sS -f -X POST " + DocUpdaterBase + "/project/" + projectId + "/doc/" + docId +
                " -H 'Content-Type: application/json' --data @" + containerFile + "\"", 60000, ct)
                .ConfigureAwait(false);
            if (!curl.IsSuccess)
                throw new InvalidOperationException("文档写入服务失败：" + curl.ErrorText.Trim());
            InvalidateZip(projectId);
        }
        finally
        {
            try { File.Delete(localTemp); } catch { /* 忽略清理失败 */ }
            _ = WslcInterop.RunAsync(
                $"exec {AyakaleafService.OverleafContainer} rm -f {containerFile}", 15000, default);
        }
    }

    /// <summary>
    /// 上传新建文件（multipart：<c>name</c> 表单真名 + <c>qqfile</c> + <c>relativePath</c>，
    /// 查询 <c>folder_id</c> 指向项目根目录；服务端自动创建父目录）。
    /// 422 重名映射为明确错误。
    /// </summary>
    public static async Task UploadFileAsync(
        string sid, string csrf, string projectId, string rootFolderId, string relPath, byte[] content,
        CancellationToken ct = default, bool isMcp = false)
    {
        using var stream = new MemoryStream(content ?? Array.Empty<byte>(), writable: false);
        await UploadCoreAsync(sid, csrf, projectId, rootFolderId, relPath, stream, ct, isMcp).ConfigureAwait(false);
    }

    /// <summary>上传本地文件为项目新文件（multipart，语义同 <see cref="UploadFileAsync"/>）。</summary>
    public static async Task UploadFileFromPathAsync(
        string sid, string csrf, string projectId, string rootFolderId, string relPath, string localAbsPath,
        CancellationToken ct = default, bool isMcp = false)
    {
        await using var stream = new FileStream(localAbsPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
        await UploadCoreAsync(sid, csrf, projectId, rootFolderId, relPath, stream, ct, isMcp).ConfigureAwait(false);
    }

    private static async Task UploadCoreAsync(
        string sid, string csrf, string projectId, string rootFolderId, string relPath, Stream stream,
        CancellationToken ct, bool isMcp)
    {
        using var fileContent = new StreamContent(stream);
        fileContent.Headers.ContentType =
            new System.Net.Http.Headers.MediaTypeHeaderValue("application/octet-stream");

        using var form = new MultipartFormDataContent();
        var fileName = Path.GetFileName(relPath);
        var directory = Path.GetDirectoryName(relPath)?.Replace('\\', '/') ?? "";
        // 服务端以表单字段 name 作为实体名（uploadFile 实证），multipart 文件名仅作占位：
        // 真名走 UTF-8 表单字段，规避 Content-Disposition 非 ASCII 文件名编码兼容性问题
        form.Add(new StringContent(fileName, Encoding.UTF8), "name");
        var safeFileField = "file" + Path.GetExtension(fileName);
        form.Add(fileContent, "qqfile", safeFileField);
        if (!string.IsNullOrEmpty(directory))
            form.Add(new StringContent(directory + "/" + fileName, Encoding.UTF8), "relativePath");

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{AyakaleafService.BaseUrl}/Project/{projectId}/upload?folder_id={rootFolderId}")
        {
            Content = form,
        };
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
        request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
        if (isMcp) request.Headers.TryAddWithoutValidation("X-Ayaka-Source", "ayaka-mcp");
        request.Headers.TryAddWithoutValidation("Accept", "application/json");

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
        {
            if (SessionExpired(response))
                InvalidateSession(sid);
            var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            if ((int)response.StatusCode == 422 && body.Contains("duplicate", StringComparison.OrdinalIgnoreCase))
                throw new InvalidOperationException("项目里已存在同名文件，上传被拒绝（可能已被其他协作者创建）。");
            throw new InvalidOperationException($"上传文件失败：服务端返回 HTTP {(int)response.StatusCode}");
        }
        InvalidateZip(projectId);
    }

    // ==================== 会话 / CSRF / 项目 zip（T006） ====================

    /// <summary>
    /// 取当前本地用户的 Overleaf 会话 ID（<c>overleaf.sid</c>）。
    /// 命中缓存直接复用，仅在无缓存或缓存被 <see cref="InvalidateSession"/> 清除后才真正登录，
    /// 避免触发服务端 /login 限流（每邮箱 10 次 / 120 秒）。
    /// </summary>
    public static async Task<string> LoginSessionAsync(CancellationToken ct = default)
    {
        var userName = CurrentUser;
        await EnsureServiceRunningAsync().ConfigureAwait(false);
        await LoginGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            RequireUser(userName);
            lock (SessionGate)
            {
                if (!string.IsNullOrEmpty(_cachedSid) && _cachedSidUser == userName) return _cachedSid;
            }
            var account = await AyakaleafAccountService.GetOrCreateAccountAsync(userName).ConfigureAwait(false);
            var sid = await AyakaleafAccountService.LoginWithRecoveryAsync(account).ConfigureAwait(false);
            RequireUser(userName);
            lock (SessionGate)
            {
                _cachedSid = sid;
                _cachedSidUser = userName;
            }
            return sid;
        }
        catch (Exception ex) when (ex is not InvalidOperationException)
        {
            throw new InvalidOperationException("登录 Overleaf 账号失败：" + ex.Message);
        }
        finally { LoginGate.Release(); }
    }

    internal static string CurrentUser => LocalUserSession.Instance.Current?.UserName ?? string.Empty;

    private static void RequireUser(string expected)
    {
        if (CurrentUser != expected) throw new InvalidOperationException("本地用户已切换，请重新操作。");
    }

    private static bool SessionExpired(HttpResponseMessage response) =>
        response.StatusCode == HttpStatusCode.Unauthorized ||
        ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } target &&
         new Uri(response.RequestMessage!.RequestUri!, target).AbsolutePath.TrimEnd('/') == "/login");

    // 浏览器跳转和工作台导航不会像 API 请求一样在收到登录重定向后自动重试。
    private static readonly SemaphoreSlim NavigationGate = new(1, 1);
    public static async Task<string> GetNavigationSessionAsync(CancellationToken ct = default)
    {
        await NavigationGate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            for (var attempt = 0; attempt < 2; attempt++)
            {
                var sid = await LoginSessionAsync(ct).ConfigureAwait(false);
                using var request = new HttpRequestMessage(HttpMethod.Get, AyakaleafService.BaseUrl + "/project");
                request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
                request.Headers.TryAddWithoutValidation("Accept", "text/html");
                using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                    .ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.OK) return sid;
                if (!SessionExpired(response))
                    throw new InvalidOperationException($"无法打开项目页（HTTP {(int)response.StatusCode}），请检查服务状态。");

                InvalidateSession(sid);
            }
            throw new InvalidOperationException("登录后仍无法访问项目页，请检查账号状态。");
        }
        finally { NavigationGate.Release(); }
    }

    /// <summary>使缓存会话失效（收到 401/登录跳转后调用，下一次取会话会重新登录）。</summary>
    public static void InvalidateSession(string? expectedSid = null)
    {
        lock (SessionGate)
        {
            if (expectedSid != null && expectedSid != _cachedSid) return;
            _cachedSid = null;
            _cachedSidUser = null;
        }
    }

    /// <summary>取会话 CSRF 令牌，登录过期或响应缺少令牌时返回 null。</summary>
    public static async Task<string?> GetSessionCsrfAsync(string sid, CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, AyakaleafService.BaseUrl + "/user/settings");
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
        request.Headers.TryAddWithoutValidation("Accept", "text/html");

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        if (SessionExpired(response))
        {
            InvalidateSession(sid);
            return null;
        }
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"获取会话令牌失败：HTTP {(int)response.StatusCode}");
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var match = Regex.Match(body, "ol-csrfToken\" content=\"([^\"]+)\"");
        return match.Success ? match.Groups[1].Value : null;
    }

    // 仅在提交写请求之前重取会话，避免重放已经生效的上传。
    internal static async Task<(string Sid, string Csrf)> GetUploadSessionAsync(CancellationToken ct)
    {
        var user = CurrentUser;
        for (int attempt = 0; attempt < 2; attempt++)
        {
            var sid = await LoginSessionAsync(ct).ConfigureAwait(false);
            var csrf = await GetSessionCsrfAsync(sid, ct).ConfigureAwait(false);
            RequireUser(user);
            if (!string.IsNullOrEmpty(csrf)) return (sid, csrf);
        }
        throw new InvalidOperationException("获取会话令牌失败，请检查登录及服务状态。");
    }

    /// <summary>下载项目 zip 原始字节；<paramref name="sid"/> 失效（登录跳转/401）时自动重登一次。</summary>
    public static async Task<byte[]> DownloadProjectZipAsync(
        string sid, string projectId, CancellationToken ct = default)
    {
        for (var attempt = 0; ; attempt++)
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get, $"{AyakaleafService.BaseUrl}/Project/{projectId}/download/zip");
            request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
            request.Headers.TryAddWithoutValidation("Accept", "application/zip");

            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            if (response.IsSuccessStatusCode)
            {
                using var buffer = new MemoryStream();
                await response.Content.CopyToAsync(buffer, ct).ConfigureAwait(false);
                return buffer.ToArray();
            }

            if (attempt == 0 && SessionExpired(response))
            {
                InvalidateSession(sid);
                sid = await LoginSessionAsync(ct).ConfigureAwait(false);
                continue;
            }
            throw new InvalidOperationException($"下载项目内容失败：服务端返回 HTTP {(int)response.StatusCode}");
        }
    }

    /// <summary>
    /// 读取项目 zip 中指定文本文件内容（读取回退通道）。
    /// 非文本扩展名或文件中不存在时返回 null。
    /// </summary>
    public static async Task<string?> ReadProjectFileTextAsync(
        string projectId, string path, CancellationToken ct = default)
    {
        if (!IsDocFile(path)) return null;
        using var zip = await OpenProjectZipAsync(projectId, ct).ConfigureAwait(false);
        var entry = FindEntry(zip, path);
        if (entry == null) return null;
        using var reader = new StreamReader(entry.Open(), Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        return await reader.ReadToEndAsync(ct).ConfigureAwait(false);
    }

    /// <summary>只读 ZIP 目录即可取得文件大小，无需解包二进制文件。</summary>
    public static async Task<long?> TryGetFileSizeAsync(string projectId, string path, CancellationToken ct = default)
    {
        try
        {
            using var zip = await OpenProjectZipAsync(projectId, ct).ConfigureAwait(false);
            return FindEntry(zip, path)?.Length;
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return null; }
    }

    private static ZipArchiveEntry? FindEntry(ZipArchive zip, string path) =>
        zip.GetEntry(path) ?? zip.Entries.FirstOrDefault(e => !e.FullName.EndsWith('/') &&
            string.Equals(NormalizeRelativePath(e.FullName), path, StringComparison.OrdinalIgnoreCase));

    private static void InvalidateZip(string projectId)
    {
        lock (ZipCacheGate)
        {
            _zipGeneration++;
            ZipCache.Remove(projectId);
        }
    }

    // 每个读取者有独立的流。写入期间开始的旧下载不能重新填充缓存。
    private static async Task<ZipArchive> OpenProjectZipAsync(string projectId, CancellationToken ct)
    {
        var user = CurrentUser;
        long generation;
        byte[]? bytes = null;
        lock (ZipCacheGate)
        {
            generation = _zipGeneration;
            if (ZipCache.TryGetValue(projectId, out var entry) && entry.User == user &&
                DateTime.UtcNow - entry.CachedUtc < ZipCacheTtl) bytes = entry.Bytes;
        }
        if (bytes != null) return new ZipArchive(new MemoryStream(bytes, false), ZipArchiveMode.Read);
        var sid = await LoginSessionAsync(ct).ConfigureAwait(false);
        bytes = await DownloadProjectZipAsync(sid, projectId, ct).ConfigureAwait(false);
        RequireUser(user);
        var archive = new ZipArchive(new MemoryStream(bytes, false), ZipArchiveMode.Read);
        lock (ZipCacheGate)
        {
            if (generation != _zipGeneration || bytes.Length > ZipCacheBytes) return archive;
            ZipCache.Remove(projectId);
            while (ZipCache.Count >= ZipCacheCapacity || ZipCache.Values.Sum(e => e.Bytes.Length) + bytes.Length > ZipCacheBytes)
                ZipCache.Remove(ZipCache.MinBy(e => e.Value.CachedUtc).Key);
            ZipCache[projectId] = new ZipCacheEntry(DateTime.UtcNow, user, bytes);
        }
        return archive;
    }

    // ==================== 编译与产物（T007） ====================

    /// <summary>
    /// 触发编译：<c>POST {BaseUrl}/project/:pid/compile</c>（会话 Cookie + X-CSRF-TOKEN，
    /// 空 JSON body，同步等待，HTTP 超时 180s）。
    /// </summary>
    /// <exception cref="InvalidOperationException">服务未运行、会话/CSRF 获取失败、HTTP 失败或超时。</exception>
    public static async Task<CompileResult> CompileAsync(string projectId, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(projectId) || !ProjectIdRegex().IsMatch(projectId))
            throw new InvalidOperationException("project_id 必须是 24 位十六进制项目标识。");

        for (var attempt = 0; ; attempt++)
        {
            var sid = await LoginSessionAsync(ct).ConfigureAwait(false);
            var csrf = await GetSessionCsrfAsync(sid, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(csrf))
            {
                // 会话可能已随服务重启失效：作废缓存并重试一次，仍失败再报错
                if (attempt == 0)
                {
                    InvalidateSession(sid);
                    continue;
                }
                throw new InvalidOperationException("获取会话令牌失败：服务未就绪或会话已失效，请重启服务后重试。");
            }

            using var request = new HttpRequestMessage(
                HttpMethod.Post, $"{AyakaleafService.BaseUrl}/project/{projectId}/compile")
            {
                Content = new StringContent("{}", Encoding.UTF8, "application/json"),
            };
            request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
            request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
            request.Headers.TryAddWithoutValidation("Accept", "application/json");

            HttpResponseMessage response;
            try
            {
                response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                    .ConfigureAwait(false);
            }
            catch (TaskCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new InvalidOperationException(
                    $"编译请求超时（{HttpTimeoutSeconds} 秒）：编译器可能排队或项目过大，请稍后重试或查看服务日志。");
            }
            catch (HttpRequestException ex)
            {
                throw new InvalidOperationException("编译请求失败：" + ex.Message);
            }

            using (response)
            {
                var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    if (attempt == 0 && SessionExpired(response))
                    {
                        InvalidateSession(sid);
                        continue;
                    }
                    throw new InvalidOperationException($"编译请求失败：服务端返回 HTTP {(int)response.StatusCode}");
                }
                return ParseCompileResult(body);
            }
        }
    }

    private static CompileResult ParseCompileResult(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            var root = doc.RootElement;
            var status = root.TryGetProperty("status", out var statusEl) && statusEl.ValueKind == JsonValueKind.String
                ? statusEl.GetString() ?? ""
                : "";

            var outputs = new List<CompileOutputFile>();
            if (root.TryGetProperty("outputFiles", out var outputFiles) &&
                outputFiles.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in outputFiles.EnumerateArray())
                {
                    outputs.Add(new CompileOutputFile(
                        GetStringProp(item, "path"),
                        GetStringProp(item, "url"),
                        GetStringProp(item, "type"),
                        GetOptionalStringProp(item, "build")));
                }
            }

            var clsi = root.TryGetProperty("clsiServerId", out var clsiEl) && clsiEl.ValueKind == JsonValueKind.String
                ? clsiEl.GetString()
                : null;
            var validation = root.TryGetProperty("validationProblems", out var vp) &&
                             vp.ValueKind != JsonValueKind.Null
                ? vp.GetRawText()
                : null;

            return new CompileResult
            {
                Status = status,
                OutputFiles = outputs,
                ClsiServerId = clsi,
                ValidationProblems = validation,
            };
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("编译响应解析失败：服务端返回内容无法识别。");
        }
    }

    private static string GetStringProp(JsonElement element, string name) =>
        element.TryGetProperty(name, out var node) && node.ValueKind == JsonValueKind.String
            ? node.GetString() ?? ""
            : "";

    /// <summary>读取可选字符串属性（缺失、非字符串或 null 时返回 null，不与「空串」混淆）。</summary>
    private static string? GetOptionalStringProp(JsonElement element, string name) =>
        element.TryGetProperty(name, out var node) && node.ValueKind == JsonValueKind.String
            ? node.GetString()
            : null;

    /// <summary>按类型查找编译产物（如 "pdf" / "log"）；不存在返回 null。</summary>
    public static CompileOutputFile? FindOutputFile(CompileResult result, string type) =>
        result.OutputFiles.FirstOrDefault(f => string.Equals(f.Type, type, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// 取回 PDF 产物并保存为 <c>%TEMP%\ayaka-mcp\&lt;projectId&gt;-&lt;时间戳&gt;.pdf</c>，
    /// 返回本机绝对路径（Agent 与启动器同机，可直接读取）。
    /// </summary>
    public static async Task<string> SavePdfOutputAsync(
        string projectId, CompileOutputFile file, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(file.Url))
            throw new InvalidOperationException("编译产物缺少下载地址。");
        var bytes = await DownloadOutputBytesAsync(file.Url, ct).ConfigureAwait(false);

        var dir = Path.Combine(Path.GetTempPath(), "ayaka-mcp");
        Directory.CreateDirectory(dir);
        var path = Path.Combine(dir, $"{projectId}-{DateTime.Now:yyyyMMddHHmmss}.pdf");
        await File.WriteAllBytesAsync(path, bytes, ct).ConfigureAwait(false);
        return Path.GetFullPath(path);
    }

    /// <summary>取日志产物尾部（≤ <paramref name="maxLines"/> 行）。</summary>
    public static async Task<string> ReadLogTailAsync(
        CompileOutputFile file, int maxLines = 120, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(file.Url))
            throw new InvalidOperationException("日志产物缺少下载地址。");
        var bytes = await DownloadOutputBytesAsync(file.Url, ct).ConfigureAwait(false);
        var text = Encoding.UTF8.GetString(bytes).Replace("\r\n", "\n");
        if (maxLines <= 0) return text;
        var lines = text.Split('\n');
        return lines.Length > maxLines ? string.Join('\n', lines[^maxLines..]) : text;
    }

    private static async Task<byte[]> DownloadOutputBytesAsync(string relativeUrl, CancellationToken ct)
    {
        var sid = await LoginSessionAsync(ct).ConfigureAwait(false);
        var url = BuildOutputUrl(relativeUrl);
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sid);
        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"下载编译产物失败：服务端返回 HTTP {(int)response.StatusCode}");
        using var buffer = new MemoryStream();
        await response.Content.CopyToAsync(buffer, ct).ConfigureAwait(false);
        return buffer.ToArray();
    }

    private static string BuildOutputUrl(string relativeUrl)
    {
        if (relativeUrl.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            relativeUrl.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return relativeUrl;
        return AyakaleafService.BaseUrl + (relativeUrl.StartsWith('/') ? relativeUrl : "/" + relativeUrl);
    }

    // ==================== 文件工具（T006 文本判定 / 路径规范化） ====================

    /// <summary>文本文档判定（写入走 doc-updater setDoc；其余视为二进制走上传）。</summary>
    public static bool IsDocFile(string relPath)
    {
        var extension = Path.GetExtension(relPath).ToLowerInvariant();
        return extension is
            ".tex" or ".sty" or ".cls" or ".bib" or ".bst" or
            ".md" or ".markdown" or ".txt" or ".csv" or
            ".json" or ".yaml" or ".yml" or ".toml" or ".xml" or
            ".html" or ".htm" or ".js" or ".ts" or ".css" or
            ".py" or ".r" or ".lua" or ".sh" or ".bat" or ".ps1" or ".texi" or ".ltx";
    }

    /// <summary>相对路径规范化：统一 <c>/</c> 分隔、去首尾空白段；含 <c>..</c> 或空段返回 null。</summary>
    internal static string? NormalizeRelativePath(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return null;
        var segments = raw.Replace('\\', '/')
            .Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (segments.Length == 0) return null;
        if (segments.Any(s => s is "." or "..")) return null;
        if (segments.Any(s => s.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)) return null;
        return string.Join('/', segments);
    }

    /// <summary>把用户输入路径归一化为项目相对路径（<c>/</c> 分隔）。</summary>
    public static string? NormalizeProjectPath(string? raw) => NormalizeRelativePath(raw);
}
