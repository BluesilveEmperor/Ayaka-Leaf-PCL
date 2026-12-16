using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.Ayakaleaf.Agent;
using PCL.Core.Logging;
using PCL.Core.Users;

namespace PCL.Core.Ayakaleaf;

/// <summary>模板画廊导入的触发方式。</summary>
public enum GalleryImportTrigger
{
    /// <summary>服务就绪后自动触发（US2）。</summary>
    Auto,

    /// <summary>设置页手动触发（US3）。</summary>
    Manual,
}

/// <summary>单个模板的导入结果状态。</summary>
public enum TemplateImportStatus
{
    /// <summary>发布成功（画廊已出现 / 已按强制更新覆盖）。</summary>
    Success,

    /// <summary>跳过（画廊已存在同名模板且未勾选强制更新，或整轮导入提前终止）。</summary>
    Skipped,

    /// <summary>导入失败（登录、上传、编译、发布任一环节出错）。</summary>
    Failed,
}

/// <summary>单个模板的导入结果。</summary>
/// <param name="TemplateId">模板标识（如 <c>thesis</c>）。</param>
/// <param name="Title">模板展示名（如「本科毕设」）。</param>
/// <param name="Status">结果状态。</param>
/// <param name="Message">结果说明：成功时为服务端模板 ID；跳过 / 失败时为原因。</param>
public sealed record TemplateImportItem(
    string TemplateId,
    string Title,
    TemplateImportStatus Status,
    string Message);

/// <summary>一轮模板画廊导入运行（US2 / US3 状态展示数据源）。</summary>
public sealed class GalleryImportRun
{
    /// <summary>触发方式（自动 / 手动）。</summary>
    public GalleryImportTrigger Trigger { get; init; }

    /// <summary>是否强制更新（服务端已存在同名模板时覆盖：version + 1）。</summary>
    public bool ForceUpdate { get; init; }

    /// <summary>本轮开始时间（UTC）。</summary>
    public DateTimeOffset StartedAtUtc { get; init; }

    /// <summary>本轮结束时间（UTC；运行中为 null）。</summary>
    public DateTimeOffset? FinishedAtUtc { get; internal set; }

    /// <summary>是否仍在运行。</summary>
    public bool IsRunning { get; internal set; }

    /// <summary>整轮未执行或提前终止的全局原因（如「服务端不支持模板画廊」「未登录本地用户」「当前账号无模板管理权限」）；完整跑完无全局异常时为 null。</summary>
    public string? NotSupportedReason { get; internal set; }

    /// <summary>逐模板导入结果（整轮未执行时按模板填充 Skipped / Failed 占位）。</summary>
    public IReadOnlyList<TemplateImportItem> Items { get; internal set; } = Array.Empty<TemplateImportItem>();
}

/// <summary>
/// 模板画廊导入服务（spec: template-gallery-import）：把 5 个内置模板
/// （TemplateLibraryService 清单）自动发布进服务端模板画廊。
/// <para>
/// 单模板管线（plan R2/R3，服务端 template-gallery 模块 2026-12 实证）：
/// 预查重（<c>GET /api/template?key=name&amp;val=&lt;标题&gt;</c>，无需登录；
/// 画廊未启用时 404）→ 上传 zip 建临时项目（<c>POST /project/new/upload</c>）→
/// 设编译器（<c>POST /project/&lt;id&gt;/settings</c>，<c>{"compiler":…}</c>）→
/// 编译并取 <c>outputFiles[].build</c>（<c>POST /project/&lt;id&gt;/compile</c>）→
/// 发布（<c>POST /template/new/&lt;pid&gt;</c>，body 含 build / override / category）→
/// 清理临时项目（<c>DELETE /Project/&lt;pid&gt;</c>）。
/// </para>
/// <para>
/// 错误语义（plan R4 / FR-005 / FR-011）：409 → 按已存在跳过；403 → 当前账号无模板
/// 管理权限；404 → 服务端不支持模板画廊（镜像过旧或画廊开关未生效），整轮终止；
/// 单模板失败记录原因后继续下一个。本服务持有独立 HttpClient（不走系统代理、
/// 不共享 Cookie 容器），会话 Cookie 与 CSRF 按请求手动附加。
/// </para>
/// </summary>
public static class TemplateGalleryImportService
{
    /// <summary>导入互斥门：同一时刻仅一轮导入；重入直接返回进行中的运行。</summary>
    private static readonly SemaphoreSlim ImportGate = new(1, 1);

    /// <summary>LastRun / IsImporting 的跨线程读写锁。</summary>
    private static readonly object StateGate = new();

    private static GalleryImportRun? _lastRun;

    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var handler = new HttpClientHandler
        {
            UseProxy = false, // 本地服务，绝不能走系统代理
            UseCookies = false, // 会话 Cookie 按请求手动附加，避免多会话互串
            AllowAutoRedirect = false, // 会话失效时的 /login 跳转按失败处理，不跟随
        };
        // 编译 + 发布单模板链路可达数分钟，超时上限对齐 CompileAsync 的 180s
        return new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(180) };
    }

    /// <summary>最近一轮导入（含进行中的运行）；从未导入过时为 null。</summary>
    public static GalleryImportRun? LastRun
    {
        get
        {
            lock (StateGate) return _lastRun;
        }
    }

    /// <summary>是否有导入正在进行。</summary>
    public static bool IsImporting
    {
        get
        {
            lock (StateGate) return _lastRun is { IsRunning: true };
        }
    }

    // ==================== 整轮编排（T007 / US2 入口） ====================

    /// <summary>
    /// 执行一轮全量导入：顺序处理 5 个内置模板，逐个容错、逐项记日志，
    /// 结果全部落在返回的 <see cref="GalleryImportRun"/> 里（除编程错误外不抛异常）。
    /// <para>
    /// 防重入（plan R10）：已有导入进行中时不再排队，直接返回该进行中的运行
    /// （自动 + 手动并发时，后到者拿到的就是占用状态）。
    /// </para>
    /// <para>
    /// 整轮终止语义：本地用户未登录 / 账号登录失败 → 全部 Skipped；
    /// 预查重 404（画廊不可用）/ 发布 403（无模板管理权限）→ 当前模板 Failed、
    /// 其余 Skipped，并记录 <see cref="GalleryImportRun.NotSupportedReason"/>；
    /// 取消 → 记「导入已取消」后正常收尾，不重抛。
    /// </para>
    /// </summary>
    /// <param name="localUserName">本地用户名（账号服务据此取/建 Ayakaleaf 账号）。</param>
    /// <param name="forceUpdate">强制更新：画廊已存在同名模板时覆盖（服务端 version+1）。</param>
    /// <param name="trigger">触发方式（自动 / 手动，仅用于记录与展示）。</param>
    /// <param name="ct">取消令牌。</param>
    public static async Task<GalleryImportRun> ImportAllAsync(
        string localUserName,
        bool forceUpdate,
        GalleryImportTrigger trigger,
        CancellationToken ct = default)
    {
        // R10 防重入：非阻塞占门，占不到即返回进行中的运行
        if (!ImportGate.Wait(0))
        {
            lock (StateGate)
            {
                if (_lastRun is { IsRunning: true } inProgress)
                {
                    LogWrapper.Info("[Ayakaleaf] 模板画廊导入已在进行中，本次触发不重复执行（返回进行中的运行）");
                    return inProgress;
                }
            }
            // 占不到门但无进行中运行 = 上轮正在收尾的极小窗口：等待占门
            await ImportGate.WaitAsync(ct).ConfigureAwait(false);
        }

        var run = new GalleryImportRun
        {
            Trigger = trigger,
            ForceUpdate = forceUpdate,
            StartedAtUtc = DateTimeOffset.UtcNow,
            IsRunning = true,
        };
        lock (StateGate) _lastRun = run;

        LogWrapper.Info("[Ayakaleaf] 模板画廊导入开始" +
            $"（{(trigger == GalleryImportTrigger.Auto ? "自动" : "手动")}{(forceUpdate ? "，强制更新" : "")}）");

        var templates = TemplateLibraryService.GetTemplates();
        var results = new Dictionary<string, TemplateImportItem>();
        string? abortReason = null;
        try
        {
            AyakaleafAccount? account = null;
            string? sessionId = null;

            // 1) 本地用户 → Ayakaleaf 账号与会话（与「一键新建」同一账号体系）
            if (string.IsNullOrWhiteSpace(localUserName))
            {
                abortReason = "当前未登录本地用户，无法确定 Ayakaleaf 账号";
            }
            else
            {
                try
                {
                    account = await AyakaleafAccountService
                        .GetOrCreateAccountAsync(localUserName).ConfigureAwait(false);
                    sessionId = await AyakaleafAccountService.LoginWithRecoveryAsync(account).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    abortReason = "导入已取消";
                }
                catch (Exception ex)
                {
                    abortReason = "登录 Ayakaleaf 账号失败：" + ex.Message;
                }
            }

            // 2) 会话 CSRF（csurf 令牌与会话绑定，须带会话 Cookie 获取）
            string? csrf = null;
            if (abortReason is null)
            {
                try
                {
                    csrf = await TemplateLibraryService.GetSessionCsrfTokenAsync(sessionId!, ct)
                        .ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    abortReason = "导入已取消";
                }
                if (csrf is null && abortReason is null)
                    abortReason = "获取会话令牌失败：服务尚未就绪或会话已失效";
            }

            // 3) 逐模板执行（FR-005：单模板失败记录原因后继续下一个）
            if (abortReason is null)
            {
                foreach (var template in templates)
                {
                    try
                    {
                        var item = await ImportOneAsync(account!, sessionId!, csrf!, template, forceUpdate, ct)
                            .ConfigureAwait(false);
                        results[template.TemplateId] = item;
                        switch (item.Status)
                        {
                            case TemplateImportStatus.Success:
                                LogWrapper.Info($"[Ayakaleaf] 画廊模板「{item.Title}」发布成功（{item.Message}）");
                                break;
                            case TemplateImportStatus.Skipped:
                                LogWrapper.Info($"[Ayakaleaf] 画廊模板「{item.Title}」跳过：{item.Message}");
                                break;
                            default:
                                LogWrapper.Warn($"[Ayakaleaf] 画廊模板「{item.Title}」导入失败：{item.Message}");
                                break;
                        }
                    }
                    catch (TemplateGalleryNotSupportedException ex)
                    {
                        // 404：画廊不可用，继续尝试必然同样失败，整轮终止
                        abortReason = ex.Message;
                        results[template.TemplateId] = new TemplateImportItem(
                            template.TemplateId, template.Title, TemplateImportStatus.Failed, ex.Message);
                        break;
                    }
                    catch (TemplatePublishForbiddenException ex)
                    {
                        // 403：无模板管理权限对当前账号是确定性的，整轮终止
                        abortReason = ex.Message;
                        results[template.TemplateId] = new TemplateImportItem(
                            template.TemplateId, template.Title, TemplateImportStatus.Failed, ex.Message);
                        break;
                    }
                    catch (OperationCanceledException)
                    {
                        abortReason = "导入已取消";
                        results[template.TemplateId] = new TemplateImportItem(
                            template.TemplateId, template.Title, TemplateImportStatus.Skipped, "导入已取消");
                        break;
                    }
                }
            }
        }
        finally
        {
            // 未执行到的模板统一补 Skipped 占位，保证 Items 恒为 5 项
            var items = new List<TemplateImportItem>();
            foreach (var template in templates)
            {
                if (results.TryGetValue(template.TemplateId, out var item))
                    items.Add(item);
                else
                    items.Add(new TemplateImportItem(template.TemplateId, template.Title,
                        TemplateImportStatus.Skipped, abortReason is null ? "未执行" : "未执行：" + abortReason));
            }

            run.Items = items;
            run.NotSupportedReason = abortReason;
            run.FinishedAtUtc = DateTimeOffset.UtcNow;
            run.IsRunning = false;

            var successCount = items.Count(i => i.Status == TemplateImportStatus.Success);
            var skippedCount = items.Count(i => i.Status == TemplateImportStatus.Skipped);
            var failedCount = items.Count(i => i.Status == TemplateImportStatus.Failed);
            var elapsed = (run.FinishedAtUtc.Value - run.StartedAtUtc).TotalSeconds;
            LogWrapper.Info("[Ayakaleaf] 模板画廊导入结束：" +
                $"成功 {successCount} / 跳过 {skippedCount} / 失败 {failedCount}（{elapsed:F0} 秒）" +
                (abortReason is null ? "" : "；" + abortReason));

            ImportGate.Release();
        }
        return run;
    }

    // ==================== 单模板导入管线（T004–T006） ====================

    /// <summary>服务端不支持模板画廊（预查重 404：镜像过旧或画廊开关未生效），整轮导入终止。</summary>
    private sealed class TemplateGalleryNotSupportedException : Exception
    {
        public TemplateGalleryNotSupportedException(string message) : base(message) { }
    }

    /// <summary>发布被拒（403）：当前账号既非站点管理员、也非「模板用户 ID」对应账号。</summary>
    private sealed class TemplatePublishForbiddenException : Exception
    {
        public TemplatePublishForbiddenException(string message) : base(message) { }
    }

    /// <summary>发布同名冲突（409）：画廊已存在同名模板（R5：按已存在跳过处理）。</summary>
    private sealed class TemplatePublishConflictException : Exception
    {
        public TemplatePublishConflictException(bool canOverride, string message) : base(message)
        {
            CanOverride = canOverride;
        }

        /// <summary>服务端判定当前账号能否覆盖该同名模板。</summary>
        public bool CanOverride { get; }
    }

    /// <summary>发布元数据默认作者（画廊「作者」列与搜索词来源之一）。</summary>
    private const string DefaultAuthorMd = "Ayaka Leaf";

    /// <summary>发布元数据默认许可。</summary>
    private const string DefaultLicense = "CC BY 4.0";

    /// <summary>
    /// 单模板导入管线（plan R2 六步）：
    /// 预查重 → 上传建临时项目 → 设编译器 → 编译校验（取 build）→ 发布 → 清理临时项目。
    /// 单模板任一步失败不抛出到调用方以外的模板循环（FR-005），
    /// 404（画廊不可用）/ 403（无模板管理权限）以专用异常上抛，由 <see cref="ImportAllAsync"/> 终止整轮。
    /// </summary>
    private static async Task<TemplateImportItem> ImportOneAsync(
        AyakaleafAccount account,
        string sessionId,
        string csrf,
        TemplateInfo template,
        bool forceUpdate,
        CancellationToken ct)
    {
        string? projectId = null;
        try
        {
            // 1) 预查重（画廊关闭时 404 → 不支持异常，整轮终止）
            var exists = await CheckTemplateExistsAsync(template.Title, ct).ConfigureAwait(false);
            if (exists && !forceUpdate)
                return new TemplateImportItem(template.TemplateId, template.Title,
                    TemplateImportStatus.Skipped, "画廊已存在同名模板");

            // 2) 打包上传，创建临时项目（发布后即删，不入用户项目列表）
            byte[] uploadZip;
            int entryCount;
            try
            {
                uploadZip = TemplateLibraryService.BuildUploadZip(template, out entryCount);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException("读取模板资源失败：" + ex.Message, ex);
            }
            if (entryCount == 0)
                throw new InvalidOperationException($"模板 {template.Title} 的内容包为空，无法导入。");

            var created = await TemplateLibraryService.UploadAndCreateAsync(
                account, sessionId, csrf, template, "画廊导入 " + template.Title, uploadZip, ct)
                .ConfigureAwait(false);
            if (created.Status != TemplateCreateStatus.Created || string.IsNullOrWhiteSpace(created.ProjectId))
                throw new InvalidOperationException(created.Error ?? "创建临时项目失败。");
            projectId = created.ProjectId;

            try
            {
                // 3) 显式设置编译器（plan R3 关键缺口：上传流程不解析 latexmkrc，
                //    不设则默认 pdflatex，中文模板编译必失败）
                await SetProjectCompilerAsync(sessionId, csrf, projectId, template.Engine, ct)
                    .ConfigureAwait(false);

                // 4) 编译并校验 PDF 产物（build 为第 5 步发布定位产物的必需参数，plan R4）
                var compile = await OverleafProjectContentService.CompileAsync(projectId, ct)
                    .ConfigureAwait(false);
                if (!compile.IsSuccess)
                    throw new InvalidOperationException(
                        $"编译失败（status={compile.Status}），请查看服务日志后重试。");
                var pdf = OverleafProjectContentService.FindOutputFile(compile, "pdf");
                if (pdf is null)
                    throw new InvalidOperationException("编译产物缺少 PDF，无法发布。");
                if (string.IsNullOrEmpty(pdf.Build))
                    throw new InvalidOperationException("编译产物缺少 build 标识，无法发布。");

                // 5) 发布进画廊（409 → 已存在跳过；403/404 → 专用异常整轮终止）
                var templateId = await PublishTemplateAsync(
                    sessionId, csrf, projectId, template, pdf.Build, forceUpdate, ct).ConfigureAwait(false);
                return new TemplateImportItem(template.TemplateId, template.Title,
                    TemplateImportStatus.Success, templateId);
            }
            finally
            {
                // 6) 清理临时项目（FR-004：失败仅记日志，不影响导入结果）
                await DeleteTempProjectAsync(sessionId, csrf, projectId, ct).ConfigureAwait(false);
            }
        }
        catch (TemplatePublishConflictException ex)
        {
            // plan R5：画廊已存在同名模板 → 按已存在跳过（覆盖预查重与发布之间的竞态），
            // canOverride=false 时在消息中说明当前账号无权覆盖
            return new TemplateImportItem(template.TemplateId, template.Title,
                TemplateImportStatus.Skipped,
                ex.CanOverride ? "画廊已存在同名模板" : "画廊已存在同名模板，且当前账号无权覆盖");
        }
        catch (TemplateGalleryNotSupportedException)
        {
            throw; // 整轮终止，由 ImportAllAsync 统一记录
        }
        catch (TemplatePublishForbiddenException)
        {
            throw; // 整轮终止，由 ImportAllAsync 统一记录
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw; // 取消向上交由 ImportAllAsync 统一收尾
        }
        catch (OperationCanceledException ex)
        {
            // 非用户取消的取消异常 = HttpClient 180s 超时（TaskCanceledException）
            return new TemplateImportItem(template.TemplateId, template.Title,
                TemplateImportStatus.Failed, "请求超时：" + ex.Message);
        }
        catch (Exception ex)
        {
            // 单模板失败记录原因，不中断其余模板（FR-005）
            return new TemplateImportItem(template.TemplateId, template.Title,
                TemplateImportStatus.Failed, ex.Message);
        }
    }

    /// <summary>
    /// 预查重：<c>GET /api/template?key=name&amp;val=&lt;标题&gt;</c>（无需登录，限流 60/min）。
    /// 画廊未启用 / 镜像过旧时返回 404 → 抛「服务端不支持模板画廊」；
    /// 响应为 <c>null</c> 表示不存在，对象表示已存在。
    /// </summary>
    private static async Task<bool> CheckTemplateExistsAsync(string title, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get,
            $"{AyakaleafService.BaseUrl}/api/template?key=name&val={Uri.EscapeDataString(title)}");
        request.Headers.TryAddWithoutValidation("Accept", "application/json");

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        var statusCode = (int)response.StatusCode;
        if (statusCode == 404)
            throw new TemplateGalleryNotSupportedException(
                "服务端不支持模板画廊（镜像过旧或画廊开关未生效），请更新运行时镜像并在服务设置中启用模板画廊后重启服务。");
        if (!response.IsSuccessStatusCode)
            throw new InvalidOperationException($"模板预查重请求失败：服务端返回 HTTP {statusCode}");

        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.ValueKind != JsonValueKind.Null;
        }
        catch (JsonException)
        {
            throw new InvalidOperationException("模板预查重响应解析失败：服务端返回内容无法识别。");
        }
    }

    /// <summary>
    /// 设置临时项目编译器：<c>POST /project/&lt;id&gt;/settings</c>，body <c>{"compiler":…}</c>
    /// （值取 <see cref="TemplateInfo.Engine"/>，如 xelatex；会话 + CSRF）。
    /// </summary>
    private static async Task SetProjectCompilerAsync(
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

    /// <summary>
    /// 发布临时项目为画廊模板：<c>POST /template/new/&lt;projectId&gt;</c>（会话 + CSRF，
    /// 需站点管理员或「模板用户 ID」对应账号）。
    /// <para>响应语义（服务端 TemplateGalleryController 实证）：200 <c>{template_id}</c> 成功；
    /// 409 同名冲突（canOverride + message）；403 无模板管理权限；400 发布被拒
    /// （缺编译产物 / 缺主文件 / 校验失败，附 message）；404 画廊路由未注册。</para>
    /// </summary>
    /// <returns>服务端模板 ID。</returns>
    private static async Task<string> PublishTemplateAsync(
        string sessionId,
        string csrf,
        string projectId,
        TemplateInfo template,
        string build,
        bool forceUpdate,
        CancellationToken ct)
    {
        var payload = new Dictionary<string, object>
        {
            ["name"] = template.Title,
            ["authorMD"] = DefaultAuthorMd,
            ["license"] = DefaultLicense,
            ["descriptionMD"] = BuildDescriptionMd(template),
            ["build"] = build,
            ["override"] = forceUpdate, // 强制更新：服务端对同名模板 version+1 并替换资产（FR-003）
        };
        var categoryKey = ResolveCategoryKey(template);
        if (categoryKey is not null)
            payload["category"] = "/templates/" + categoryKey; // 与画廊列表过滤格式一致（plan R6）

        using var request = new HttpRequestMessage(
            HttpMethod.Post, $"{AyakaleafService.BaseUrl}/template/new/{projectId}")
        {
            Content = new StringContent(
                JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json"),
        };
        request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sessionId);
        request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);
        request.Headers.TryAddWithoutValidation("Accept", "application/json");

        using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
            .ConfigureAwait(false);
        var statusCode = (int)response.StatusCode;
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);

        switch (statusCode)
        {
            case 200:
            {
                try
                {
                    using var doc = JsonDocument.Parse(body);
                    if (doc.RootElement.TryGetProperty("template_id", out var idElement) &&
                        idElement.ValueKind == JsonValueKind.String &&
                        !string.IsNullOrEmpty(idElement.GetString()))
                        return idElement.GetString()!;
                }
                catch (JsonException)
                {
                    // 落到下方通用失败文案
                }
                throw new InvalidOperationException("发布响应缺少模板标识，发布结果未知。");
            }
            case 409:
            {
                // R5：覆盖「预查重与发布之间被手动删除/创建」的竞态，一律按已存在跳过
                var canOverride = TryReadBoolProp(body, "canOverride");
                throw new TemplatePublishConflictException(canOverride != false,
                    canOverride == false
                        ? "画廊已存在同名模板且当前账号无权覆盖"
                        : "画廊已存在同名模板");
            }
            case 403:
                throw new TemplatePublishForbiddenException(
                    "当前账号无模板管理权限（需站点管理员或「模板用户 ID」对应账号），" +
                    "请在服务设置中把「模板用户 ID」配为该账号的用户 ID 后重启服务。");
            case 404:
                throw new TemplateGalleryNotSupportedException(
                    "服务端不支持模板画廊（镜像过旧或画廊开关未生效），" +
                    "请更新运行时镜像并在服务设置中启用模板画廊后重启服务。");
            default:
            {
                var serverMessage = TryReadStringProp(body, "message");
                throw new InvalidOperationException(string.IsNullOrEmpty(serverMessage)
                    ? $"发布请求失败：服务端返回 HTTP {statusCode}"
                    : $"发布被服务端拒绝：{serverMessage}");
            }
        }
    }

    /// <summary>
    /// 清理临时项目：<c>DELETE /Project/&lt;projectId&gt;</c>（会话 + CSRF）。
    /// 任何失败只记告警日志，不影响导入结果（FR-004 / R10：中断安全，孤儿项目可手删）。
    /// </summary>
    private static async Task DeleteTempProjectAsync(
        string sessionId, string csrf, string projectId, CancellationToken ct)
    {
        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Delete, $"{AyakaleafService.BaseUrl}/Project/{projectId}");
            request.Headers.TryAddWithoutValidation("Cookie", "overleaf.sid=" + sessionId);
            request.Headers.TryAddWithoutValidation("X-CSRF-TOKEN", csrf);

            using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct)
                .ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
                LogWrapper.Warn($"[Ayakaleaf] 清理画廊导入临时项目 {projectId} 失败：HTTP {(int)response.StatusCode}");
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, $"[Ayakaleaf] 清理画廊导入临时项目 {projectId} 失败");
        }
    }

    // ==================== 发布元数据（T005 / FR-006 / FR-008） ====================

    /// <summary>
    /// 构造发布描述：模板场景描述 + 搜索关键词行。
    /// 画廊搜索对 name/authorMD/descriptionMD 做正则匹配（服务端 getCategoryTemplates 实证），
    /// 关键词写入描述即可命中中文与英文检索（FR-006）。
    /// </summary>
    private static string BuildDescriptionMd(TemplateInfo template) =>
        template.Description + "\n\n关键词：" + GetSearchKeywords(template.TemplateId);

    /// <summary>按模板标识取搜索关键词（写入 descriptionMD，供画廊关键词搜索命中）。</summary>
    private static string GetSearchKeywords(string templateId) => templateId switch
    {
        "exam" => "试卷 考试 出卷 期中 期末 单元测验 中学 选择题 填空题 解答题 exam paper test",
        "answersheet" => "答题卡 涂卡 准考证号 客观题 主观题 密封线 answer sheet",
        "thesis" => "毕设 毕业设计 毕业论文 本科 论文 参考文献 GB/T 7714 学位论文 thesis",
        "contest" => "竞赛 数学建模 建模 报告 摘要 模型 contest 数模",
        "journal" => "期刊 投稿 双栏 学术论文 中文期刊 中图分类号 journal paper",
        _ => templateId,
    };

    /// <summary>
    /// 解析模板对应的画廊分类 key（category 取 <c>/templates/&lt;key&gt;</c>，与
    /// Settings.templateLinks[].url 同格式）。<c>Config.Ayakaleaf.TemplateCategories</c>
    /// → <c>OVERLEAF_TEMPLATE_CATEGORIES</c> 为空格分隔的 key 列表（服务端 index.mjs 实证），
    /// 匹配优先级：key 与模板标识相同（exam/answersheet/thesis/…）＞ key 与场景分类相同
    /// （Exam→exam、Thesis→thesis、Contest→contest、Journal→journal）。
    /// 未配置或不包含匹配 key 时返回 null：发布不传 category 字段，
    /// 模板仍可发布并出现在画廊「All templates」全量分类下（FR-008）。
    /// </summary>
    private static string? ResolveCategoryKey(TemplateInfo template)
    {
        var raw = Config.Ayakaleaf.TemplateCategories?.Trim();
        if (string.IsNullOrEmpty(raw))
            return null;
        var sceneKey = template.Category.ToString().ToLowerInvariant();
        foreach (var token in raw.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries))
        {
            if (string.Equals(token, template.TemplateId, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(token, sceneKey, StringComparison.OrdinalIgnoreCase))
                return token;
        }
        return null;
    }

    /// <summary>读取 JSON 响应中的字符串属性（缺失 / 非字符串时返回 null）。</summary>
    private static string? TryReadStringProp(string body, string name)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty(name, out var node) &&
                   node.ValueKind == JsonValueKind.String
                ? node.GetString()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    /// <summary>读取 JSON 响应中的布尔属性（缺失 / 非布尔时返回 null）。</summary>
    private static bool? TryReadBoolProp(string body, string name)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            return doc.RootElement.TryGetProperty(name, out var node) &&
                   node.ValueKind is JsonValueKind.True or JsonValueKind.False
                ? node.ValueKind == JsonValueKind.True
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
