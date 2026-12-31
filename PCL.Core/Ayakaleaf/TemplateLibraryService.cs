using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using PCL.Core.Logging;

namespace PCL.Core.Ayakaleaf;

/// <summary>内置模板分类（对应 plan R9：<c>exam / thesis / contest / journal</c>）。</summary>
public enum TemplateCategory
{
    /// <summary>中学试卷。</summary>
    Exam,

    /// <summary>本科毕设。</summary>
    Thesis,

    /// <summary>竞赛报告。</summary>
    Contest,

    /// <summary>国内期刊投稿。</summary>
    Journal,
}

/// <summary>
/// 内置中文模板元数据（US10 / FR-015，对应 plan R9 TemplateInfo）。
/// 模板包以版本化 zip 资源随启动器分发：<c>Resources/ayakaleaf/templates/&lt;TemplateId&gt;.zip</c>
/// （zip 内含 <c>template.json</c>、<c>preview.png</c> 与 <c>content/</c> 内容树）。
/// </summary>
/// <param name="TemplateId">模板标识（与资源 zip 文件名一致，如 <c>thesis</c>）。</param>
/// <param name="Category">场景分类。</param>
/// <param name="Title">展示名称（如「本科毕设」）。</param>
/// <param name="Description">场景与用法说明。</param>
/// <param name="Version">模板内容版本（SemVer，随资源包更新递增）。</param>
/// <param name="Entry">入口文件（项目内相对路径，如 <c>main.tex</c>）。</param>
/// <param name="Engine">推荐编译引擎（如 <c>xelatex</c>）。</param>
/// <param name="MinImageVariant">所需最低镜像变体（<c>full</c>=任意变体可编译）。</param>
public sealed record TemplateInfo(
    string TemplateId,
    TemplateCategory Category,
    string Title,
    string Description,
    string Version,
    string Entry,
    string Engine,
    string MinImageVariant)
{
    /// <summary>模板内容包的 WPF 打包资源路径（<c>&lt;Resource Include="Resources\**" /&gt;</c> 自动嵌入）。</summary>
    internal JsonElement? Collection { get; init; }
    public bool OnDemand => Collection.HasValue;
    public string PackageResourcePath => $"Resources/ayakaleaf/templates/{TemplateId}.zip";
}

/// <summary>一键新建结果状态。</summary>
public enum TemplateCreateStatus
{
    /// <summary>创建成功。</summary>
    Created,

    /// <summary>创建失败（账号、网络或服务端任一环节出错）。</summary>
    Failed,
}

/// <summary>
/// 一键新建结果。<paramref name="ProjectId"/> 为 Overleaf 项目标识，
/// 拼接 <c>/project/&lt;ProjectId&gt;</c> 即工作台路径；
/// <paramref name="Account"/>/<paramref name="SessionId"/> 为创建过程登录所得凭据，
/// 供调用方直接打开工作台窗口。
/// </summary>
/// <param name="Status">结果状态。</param>
/// <param name="ProjectId">项目标识（仅 <see cref="TemplateCreateStatus.Created"/> 时有值）。</param>
/// <param name="Error">失败原因（仅 <see cref="TemplateCreateStatus.Failed"/> 时有值）。</param>
/// <param name="Account">登录所用账号（仅 Created 时有值）。</param>
/// <param name="SessionId">登录所得 <c>overleaf.sid</c>（仅 Created 时有值）。</param>
public sealed record TemplateCreateResult(
    TemplateCreateStatus Status,
    string? ProjectId,
    string? Error,
    AyakaleafAccount? Account,
    string? SessionId)
{
    /// <summary>项目已创建，但服务端未确认编译器设置。应打开原项目，避免重复上传。</summary>
    public bool CompilerSetupFailed { get; init; }

    /// <summary>创建成功。</summary>
    public static TemplateCreateResult Created(
        AyakaleafAccount account, string sessionId, string projectId) =>
        new(TemplateCreateStatus.Created, projectId, null, account, sessionId);

    /// <summary>创建失败。</summary>
    public static TemplateCreateResult Fail(string error) =>
        new(TemplateCreateStatus.Failed, null, error, null, null);
}

/// <summary>
/// 内置中文模板库服务（US10 / FR-015）：模板索引、预览图与「一键新建」。
/// <para>
/// 分发：模板包（<c>template.json</c> + <c>preview.png</c> + <c>content/</c>）以版本化
/// zip 随启动器嵌入 <c>Resources/ayakaleaf/templates/</c>，后续可经在线更新通道替换；
/// 「一键新建」仅读取资源创建新项目，不覆盖既有项目（FR-015 / AC3）。
/// </para>
/// <para>
/// 创建链路（镜像内 <c>web/app/src/router.mjs</c> 与
/// <c>Features/Uploads/UploadsRouter.mjs</c>、<c>ProjectUploadController.mjs</c>，2026-11 实证）：
/// 本地账号登录 → 取会话 CSRF（<c>GET /user/settings</c> 解析 <c>ol-csrfToken</c>）→
/// <c>POST /project/new/upload</c>（multipart，文件字段 <c>qqfile</c>，
/// 表单字段 <c>name</c> 携带「项目名.zip」；<c>X-CSRF-TOKEN</c> 请求头过 csurf，
/// 会话经 <c>overleaf.sid</c> Cookie 鉴权）→ 响应 <c>{ success, project_id }</c>。
/// 服务端按官方导入流程解压全目录、识别根文档并生成唯一项目名，与手动「上传项目」行为一致。
/// </para>
/// <para>
/// 本服务持有独立 HttpClient（不走系统代理、不共享账号服务的 Cookie 容器），
/// 会话 Cookie 按请求手动附加，避免与登录流程的会话状态互串。
/// </para>
/// </summary>
public static class TemplateLibraryService
{
    /// <summary>上传超时：服务端解压导入可能耗时数秒，上限对齐 <c>projectUploadTimeout</c> 默认值（120s）。</summary>
    private static readonly TimeSpan UploadTimeout = TimeSpan.FromSeconds(120);

    private static readonly HttpClient Http = CreateClient();

    /// <summary>模板清单（代码级注册表，与资源 zip 一一对应；资源缺失时对应条目加载失败并报错）。</summary>
    private static readonly IReadOnlyList<TemplateInfo> Templates = new[]
    {
        new TemplateInfo("exam", TemplateCategory.Exam, "中学试卷",
            "适用于中学各学科单元测验、期中期末试卷排版，内置选择、填空、解答三种题型版式，带左侧密封线与阅卷评分表，替换题目即可使用。",
            "1.1.0", "main.tex", "xelatex", "full"),
        new TemplateInfo("answersheet", TemplateCategory.Exam, "高中答题卡",
            "与「中学试卷」配套的答题卡：准考证号涂点区、客观题填涂区与主观题作答框齐备，左侧带密封线与条形码粘贴处，改题号数量即可用于任意学科。",
            "1.0.0", "main.tex", "xelatex", "full"),
        new TemplateInfo("thesis", TemplateCategory.Thesis, "本科毕设",
            "面向本科毕业设计（论文）撰写：封面、摘要、目录、分章正文、GB/T 7714 参考文献与致谢一应俱全，章节文件独立存放便于协作。",
            "1.0.0", "main.tex", "xelatex", "full"),
        new TemplateInfo("contest", TemplateCategory.Contest, "竞赛报告",
            "数学建模等学科竞赛报告模板：独立摘要页、问题重述、模型假设、符号说明、模型建立与求解、模型评价与附录代码，符合通行评审版式。",
            "1.0.0", "main.tex", "xelatex", "full"),
        new TemplateInfo("journal", TemplateCategory.Journal, "国内期刊投稿",
            "国内科技期刊通用双栏版式：通栏标题作者摘要、关键词与中图分类号齐备，正文五号双栏，参考文献按 GB/T 7714 著录，投稿前按目标期刊简则微调即可。",
            "1.0.0", "main.tex", "xelatex", "full"),
    };

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler
        {
            UseProxy = false, // 本地服务，绝不能走系统代理
            UseCookies = false, // 会话 Cookie 按请求手动附加，避免多会话互串
            AllowAutoRedirect = false, // 会话失效时的 /login 跳转按失败处理，不跟随
        };
        return new HttpClient(handler) { Timeout = UploadTimeout };
    }

    /// <summary>取全部内置模板（US10 AC1：按场景分类的模板列表）。</summary>
    public static IReadOnlyList<TemplateInfo> GetTemplates() => Templates;

    /// <summary>按标识取模板；不存在时返回 null。</summary>
    public static TemplateInfo? GetTemplate(string templateId) =>
        Templates.FirstOrDefault(t =>
            string.Equals(t.TemplateId, templateId, StringComparison.OrdinalIgnoreCase));

    /// <summary>按模板标识取搜索关键词（写入 descriptionMD，供画廊关键词搜索命中）。</summary>
    internal static string GetSearchKeywords(string templateId) => templateId switch
    {
        "exam" => "试卷 考试 出卷 期中 期末 单元测验 中学 选择题 填空题 解答题 exam paper test",
        "answersheet" => "答题卡 涂卡 准考证号 客观题 主观题 密封线 answer sheet",
        "thesis" => "毕设 毕业设计 毕业论文 本科 论文 参考文献 GB/T 7714 学位论文 thesis",
        "contest" => "竞赛 数学建模 建模 报告 摘要 模型 contest 数模",
        "journal" => "期刊 投稿 双栏 学术论文 中文期刊 中图分类号 journal paper",
        _ => templateId,
    };

    /// <summary>本地画廊另含高校与期刊起步工程，仅由用户主动创建，不参与服务启动时的全量编译。</summary>
    public static TemplateInfo? GetGalleryTemplate(string id)
    {
        var builtIn = GetTemplate(id);
        if (builtIn is not null) return builtIn;
        bool journal = Regex.IsMatch(id, @"^jr-[a-z]{2,16}\z");
        if (!journal && !Regex.IsMatch(id, @"^[a-z]{2,12}-(bachelor|master|doctor)\z")) return null;

        if (Collected.Value.TryGetValue(id, out var collected)) return collected;
        using var package = OpenPackage($"Resources/ayakaleaf/templates/{id}.zip");
        var manifest = package?.GetEntry("template.json");
        if (manifest is null) return null;
        using var stream = manifest.Open();
        using var doc = JsonDocument.Parse(stream);
        var meta = doc.RootElement;
        string Read(string key) => meta.GetProperty(key).GetString() ?? throw new InvalidDataException(key);
        var engine = Read("engine");
        if (Read("id") != id || Read("entry") != "main.tex" ||
            Read("category") != (journal ? "journal" : "thesis") ||
            (engine != "xelatex" && !(journal && engine == "pdflatex"))) return null;
        return new TemplateInfo(id, journal ? TemplateCategory.Journal : TemplateCategory.Thesis, Read("title"), Read("description"),
            Read("version"), Read("entry"), engine, Read("minImageVariant"));
    }

    // 画廊清单随版本分发。启动、列表和预览均不访问模板仓库。
    private static readonly Lazy<Dictionary<string, TemplateInfo>> Collected = new(() =>
    {
        using var input = Application.GetResourceStream(new Uri(
            "pack://application:,,,/Resources/ayakaleaf/gallery/catalog.js"))!.Stream;
        using var reader = new StreamReader(input);
        var text = reader.ReadToEnd();
        using var catalog = JsonDocument.Parse(text[text.IndexOf('[')..(text.LastIndexOf(']') + 1)]);
        var items = new Dictionary<string, TemplateInfo>();
        foreach (var row in catalog.RootElement.EnumerateArray())
        foreach (var variant in row.GetProperty("options").EnumerateObject())
        {
            var option = variant.Value;
            if (!option.TryGetProperty("files", out _)) continue;
            var id = option.GetProperty("id").GetString()!;
            var title = row.GetProperty("title").GetString() + (variant.Name == "m" ? "硕士学位论文" : "本科毕业论文");
            items.Add(id, new TemplateInfo(id, TemplateCategory.Thesis, title,
                option.GetProperty("note").GetString()!, "1.0.0", "main.tex", "xelatex", "full")
                { Collection = option.Clone() });
        }
        return items;
    });

    public static string GalleryZipScript => BrowserGalleryBundle.ZipScript();

    private static readonly HttpClient Sources = new(new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false })
        { Timeout = TimeSpan.FromSeconds(35) };
    private static readonly SemaphoreSlim Downloads = new(4);
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, SemaphoreSlim> FileLocks = new();

    internal static async Task<byte[]> ReadSourceAsync(JsonElement file, string revision, string cache,
        System.Net.Http.HttpClient client, CancellationToken ct)
    {
        var hash = file.GetProperty("sha256").GetString()!;
        int length = file.GetProperty("size").GetInt32();
        var path = file.GetProperty("path").GetString()!;
        if (!Regex.IsMatch(hash, @"\A[0-9a-f]{64}\z") || !Regex.IsMatch(revision, @"\A[0-9a-f]{40}\z") ||
            length is <= 0 or > 8388608 || path.Split('/').Any(part => part is "" or "." or ".."))
            throw new InvalidDataException("模板清单无效。");

        bool Valid(byte[] data) => data.Length == length &&
            Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(data)).Equals(hash, StringComparison.OrdinalIgnoreCase);
        var target = Path.Combine(cache, hash);
        var gate = FileLocks.GetOrAdd(hash, _ => new SemaphoreSlim(1));
        await gate.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            try
            {
                if (new FileInfo(target) is { Exists: true } info && info.Length == length)
                {
                    var local = await File.ReadAllBytesAsync(target, ct).ConfigureAwait(false);
                    if (Valid(local)) return local;
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }

            await Downloads.WaitAsync(ct).ConfigureAwait(false);
            byte[] data;
            try
            {
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                timeout.CancelAfter(TimeSpan.FromSeconds(35));
                var url = "https://raw.githubusercontent.com/BluesilveEmperor/LaTeX-Templates-Collected/" +
                    revision + "/" + string.Join("/", path.Split('/').Select(Uri.EscapeDataString));
                using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                    .ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
                data = new byte[length];
                await stream.ReadExactlyAsync(data, timeout.Token).ConfigureAwait(false);
                if (await stream.ReadAsync(new byte[1], timeout.Token).ConfigureAwait(false) != 0 || !Valid(data))
                    throw new InvalidDataException($"模板文件校验失败：{path}");
            }
            finally { Downloads.Release(); }

            var temp = target + "." + Guid.NewGuid().ToString("N");
            try
            {
                Directory.CreateDirectory(cache);
                await File.WriteAllBytesAsync(temp, data, ct).ConfigureAwait(false);
                File.Move(temp, target, true);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                LogWrapper.Warn(ex, "模板缓存写入失败");
            }
            finally
            {
                try { File.Delete(temp); } catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
            }
            return data;
        }
        finally { gate.Release(); }
    }

    internal static async Task<byte[]> CollectAsync(TemplateInfo template, System.Net.Http.HttpClient client, string cache, CancellationToken ct)
    {
        var opt = template.Collection!.Value;
        var revision = opt.GetProperty("revision").GetString()!;
        var files = opt.GetProperty("files");
        if (!files.TryGetProperty(template.Entry, out _)) throw new InvalidDataException("模板缺少主文件。");
        var sources = await Task.WhenAll(files.EnumerateObject().Select(async item =>
        {
            var data = await ReadSourceAsync(item.Value, revision, cache, client, ct).ConfigureAwait(false);
            if (item.Value.TryGetProperty("replace", out var edits))
            {
                var text = Encoding.UTF8.GetString(data);
                foreach (var edit in edits.EnumerateArray()) text = text.Replace(edit[0].GetString()!, edit[1].GetString());
                data = Encoding.UTF8.GetBytes(text);
            }
            return (item.Name, data);
        })).ConfigureAwait(false);
        using var buffer = new MemoryStream();
        using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
        {
            foreach (var (name, data) in sources)
            {
                using var entry = zip.CreateEntry(name).Open();
                entry.Write(data);
            }
        }
        return buffer.ToArray();
    }

    public static async Task<byte[]> ExportProjectZipAsync(TemplateInfo template, CancellationToken ct = default)
    {
        if (!template.OnDemand) return ExportProjectZip(template);
        try
        {
            var cache = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "AyakaLauncher", "template-cache");
            return await CollectAsync(template, Sources, cache, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new IOException("未能下载模板，请检查 GitHub 连接和模板版本后重试。" + ex.Message, ex);
        }
    }

    /// <summary>同步导出内置模板，不包含预览和元数据。</summary>
    public static byte[] ExportProjectZip(TemplateInfo template)
    {
        var bytes = BuildUploadZip(template, out var count);
        if (count == 0)
            throw new InvalidDataException($"模板 {template.Title} 的内容包为空。");
        return bytes;
    }

    /// <summary>
    /// 读取模板预览图（zip 内 <c>preview.png</c>）。
    /// </summary>
    /// <returns>PNG 字节；资源缺失或格式非法时返回 null（页面显示占位）。</returns>
    public static byte[]? LoadPreview(TemplateInfo template)
    {
        if (template.OnDemand)
        {
            using var image = Application.GetResourceStream(new Uri(
                $"pack://application:,,,/Resources/ayakaleaf/gallery/{template.TemplateId}.png"))?.Stream;
            if (image == null) return null;
            using var png = new MemoryStream();
            image.CopyTo(png);
            return png.ToArray();
        }
        using var zip = OpenPackage(template.PackageResourcePath);
        var entry = zip?.GetEntry("preview.png");
        if (entry is null)
            return null;
        using var stream = entry.Open();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        return buffer.ToArray();
    }

    /// <summary>
    /// 一键新建：把模板 <c>content/</c> 树经服务端项目创建入口写入新项目（FR-015）。
    /// 全链路（登录 → CSRF → 上传导入）任一环节失败均不抛异常，以状态结果返回。
    /// </summary>
    /// <param name="template">目标模板。</param>
    /// <param name="localUserName">本地用户名（账号服务据此取/建账号）。</param>
    /// <param name="projectName">项目显示名；缺省取模板标题。服务端重名时自动加序号。</param>
    /// <param name="ct">取消令牌。</param>
    public static async Task<TemplateCreateResult> CreateProjectFromTemplateAsync(
        TemplateInfo template,
        string localUserName,
        string? projectName = null,
        CancellationToken ct = default)
    {
        var displayName = string.IsNullOrWhiteSpace(projectName) ? template.Title : projectName.Trim();

        // 1) 打包内容树（在异步等待前完成，资源访问失败即快速失败）
        byte[] uploadZip;
        try
        {
            uploadZip = await ExportProjectZipAsync(template, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return TemplateCreateResult.Fail($"读取模板 {template.Title} 资源失败：" + ex.Message);
        }

        // 2) 账号与登录（沿用账号服务，保证与工作台同一账号体系）
        AyakaleafAccount account;
        string sessionId;
        try
        {
            account = await AyakaleafAccountService
                .GetOrCreateAccountAsync(localUserName).ConfigureAwait(false);
            sessionId = await AyakaleafAccountService.LoginWithRecoveryAsync(account).ConfigureAwait(false);
        }
        catch (AyakaleafAccountException ex)
        {
            return TemplateCreateResult.Fail("登录 Ayakaleaf 服务失败：" + ex.Message);
        }
        catch (Exception ex)
        {
            return TemplateCreateResult.Fail("登录 Ayakaleaf 服务失败：" + ex.Message);
        }

        // 3) 会话 CSRF（与登录页令牌不同：csurf 令牌与会话绑定，须带会话 Cookie 获取）
        string? csrf;
        try
        {
            csrf = await GetSessionCsrfTokenAsync(sessionId, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return TemplateCreateResult.Fail("获取会话令牌失败：" + ex.Message);
        }
        if (csrf is null)
            return TemplateCreateResult.Fail("获取会话令牌失败：服务尚未就绪或会话已失效。");

        // 4) 上传导入：POST /project/new/upload（multipart：name + qqfile）
        try
        {
            var created = await UploadAndCreateAsync(account, sessionId, csrf, template, displayName, uploadZip, ct)
                .ConfigureAwait(false);
            if (created.Status != TemplateCreateStatus.Created) return created;

            // 上传只创建项目，不会根据模板元数据自动选择中文编译器。
            try
            {
                await SetProjectCompilerAsync(sessionId, csrf, created.ProjectId!, template.Engine, ct)
                    .ConfigureAwait(false);
                return created;
            }
            catch (Exception ex)
            {
                LogWrapper.Warn(ex, $"[Ayakaleaf] 模板项目 {created.ProjectId} 已创建，但编译器设置未确认");
                return created with { CompilerSetupFailed = true };
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return TemplateCreateResult.Fail("创建项目请求失败：" + ex.Message);
        }
    }

    /// <summary>
    /// 为新建项目和画廊临时项目设置编译器：<c>POST /project/&lt;id&gt;/settings</c>，body <c>{"compiler":…}</c>
    /// （值取 <see cref="TemplateInfo.Engine"/>，如 xelatex；会话 + CSRF）。
    /// </summary>
    internal static async Task SetProjectCompilerAsync(
        string sessionId, string csrf, string projectId, string compiler, CancellationToken ct)
    {
        var payload = JsonSerializer.Serialize(new Dictionary<string, string> { ["compiler"] = compiler });
        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{AyakaleafService.BaseUrl}/project/{projectId}/settings")
        {
            Content = new StringContent(payload, Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sessionId);
        request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException(
                $"设置编译器（{compiler}）失败：服务端返回 HTTP {(int)response.StatusCode}");
    }

    /// <summary>打开模板包 zip（WPF 打包资源）。</summary>
    private static ZipArchive? OpenPackage(string resourcePath)
    {
        try
        {
            using var stream = Application.GetResourceStream(
                new Uri($"pack://application:,,,/{resourcePath}", UriKind.Absolute))?.Stream;
            if (stream is null) return null;
            using var buffer = new MemoryStream();
            stream.CopyTo(buffer);
            return new ZipArchive(new MemoryStream(buffer.ToArray(), writable: false), ZipArchiveMode.Read);
        }
        catch (IOException) { return null; }
        catch (InvalidDataException) { return null; }
    }

    /// <summary>
    /// 把模板包内 <c>content/</c> 树重打包为上传 zip（条目前缀剥离，<c>main.tex</c> 落在 zip 根）。
    /// 上传后服务端解压即得项目目录树；<c>template.json</c>/<c>preview.png</c> 等元数据不进项目。
    /// 供「一键新建」与模板画廊导入（TemplateGalleryImportService）共用。
    /// </summary>
    internal static byte[] BuildUploadZip(TemplateInfo template, out int entryCount)
    {
        using var package = OpenPackage(template.PackageResourcePath);
        if (package is null)
            throw new InvalidOperationException($"未找到模板资源 {template.PackageResourcePath}。");

        var buffer = new MemoryStream();
        using (var upload = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            entryCount = 0;
            if (package.GetEntry("content/" + template.Entry) is null)
                throw new InvalidDataException($"模板 {template.Title} 缺少入口文件 {template.Entry}。");
            foreach (var entry in package.Entries)
            {
                if (!entry.FullName.StartsWith("content/", StringComparison.OrdinalIgnoreCase))
                    continue;
                var targetName = entry.FullName["content/".Length..];
                if (string.IsNullOrEmpty(targetName) || entry.FullName.EndsWith('/'))
                    continue; // 目录条目：ZipArchive 按文件条目路径自动建目录
                var newEntry = upload.CreateEntry(targetName, CompressionLevel.Optimal);
                using var source = entry.Open();
                using var target = newEntry.Open();
                source.CopyTo(target);
                entryCount++;
            }
        }

        return buffer.ToArray();
    }

    /// <summary>
    /// 取会话 CSRF 令牌：<c>GET /user/settings</c>（带会话 Cookie）解析 <c>ol-csrfToken</c>。
    /// 非 200（含会话失效跳登录页）返回 null。与账号服务同名私有实现策略一致，
    /// 但本服务不经共享 Cookie 容器，改为手动附加 <c>overleaf.sid</c>。
    /// 供「一键新建」与模板画廊导入（TemplateGalleryImportService）共用。
    /// </summary>
    internal static async Task<string?> GetSessionCsrfTokenAsync(string sessionId, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(
            HttpMethod.Get, AyakaleafService.BaseUrl + "/user/settings");
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sessionId);
        request.Headers.TryAddWithoutValidation("Accept", "text/html");

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        if (!response.IsSuccessStatusCode)
            return null;

        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        var match = Regex.Match(body, "ol-csrfToken\" content=\"([^\"]+)\"");
        return match.Success ? match.Groups[1].Value : null;
    }

    /// <summary>上传模板内容并创建项目；解析响应 <c>{ success, project_id }</c>。供「一键新建」与模板画廊导入共用。</summary>
    internal static async Task<TemplateCreateResult> UploadAndCreateAsync(
        AyakaleafAccount account,
        string sessionId,
        string csrf,
        TemplateInfo template,
        string displayName,
        byte[] uploadZip,
        CancellationToken ct)
    {
        // 文件字段固定 ASCII 文件名（multipart 头编码稳妥），展示名经 name 表单字段（UTF-8）传递
        using var fileContent = new ByteArrayContent(uploadZip);
        fileContent.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/zip");

        using var form = new MultipartFormDataContent();
        form.Add(new StringContent(displayName + ".zip", Encoding.UTF8), "name");
        form.Add(fileContent, "qqfile", "template.zip");

        using var request = new HttpRequestMessage(
            HttpMethod.Post, AyakaleafService.BaseUrl + "/project/new/upload")
        {
            Content = form,
        };
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sessionId);
        request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");

        HttpResponseMessage response;
        try
        {
            response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return TemplateCreateResult.Fail("无法连接 Ayakaleaf 服务：" + ex.Message);
        }

        using (response)
        {
            var statusCode = (int)response.StatusCode;
            if (!response.IsSuccessStatusCode)
                return TemplateCreateResult.Fail(
                    $"服务端拒绝创建项目（HTTP {statusCode}），请稍后重试。");

            string body;
            try
            {
                body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return TemplateCreateResult.Fail("读取服务端响应失败：" + ex.Message);
            }

            try
            {
                using var doc = JsonDocument.Parse(body);
                var root = doc.RootElement;
                var projectId = root.TryGetProperty("project_id", out var idElement) &&
                                idElement.ValueKind == JsonValueKind.String
                    ? idElement.GetString()
                    : null;
                if (string.IsNullOrWhiteSpace(projectId))
                    return TemplateCreateResult.Fail("服务端响应缺少项目标识，创建未完成。");
                LogWrapper.Info($"[Ayakaleaf] 模板创建项目成功：{template.TemplateId} → {projectId}");
                return TemplateCreateResult.Created(account, sessionId, projectId!);
            }
            catch (JsonException)
            {
                return TemplateCreateResult.Fail("服务端响应解析失败，创建结果未知。");
            }
        }
    }
}
