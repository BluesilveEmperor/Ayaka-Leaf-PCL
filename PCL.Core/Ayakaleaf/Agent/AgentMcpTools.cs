using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>
/// 本机 MCP 工具注册表：Ayakaleaf 服务管理、Overleaf 项目发现，
/// 以及项目文件列出 / 读取 / 写入与编译（经启动器本机单连接，委托 <see cref="OverleafProjectContentService"/>）。
/// </summary>
internal static partial class AgentMcpTools
{
    /// <summary>项目 ObjectId 校验。</summary>
    [GeneratedRegex("^[0-9a-fA-F]{24}$")]
    private static partial Regex ProjectIdRegex();

    /// <summary>允许读取日志的容器白名单。</summary>
    private static readonly string[] LogContainers =
    {
        AyakaleafService.OverleafContainer,
        AyakaleafService.MongoContainer,
        AyakaleafService.RedisContainer,
        AyakaleafService.GitBridgeContainer,
    };

    private static readonly IReadOnlyList<McpToolDefinition> ToolList = BuildTools();

    /// <summary>全部工具定义。</summary>
    public static IReadOnlyList<McpToolDefinition> All => ToolList;

    /// <summary>按名称查找工具；不存在返回 null。</summary>
    public static McpToolDefinition? Find(string name) =>
        ToolList.FirstOrDefault(t => string.Equals(t.Name, name, StringComparison.Ordinal));

    private static List<McpToolDefinition> BuildTools() => new()
    {
        new McpToolDefinition(
            "ayakaleaf_status",
            "查看本机 Ayakaleaf（Overleaf）服务栈状态：是否已部署、探活结果、容器列表、站点/语言端口、" +
            "已启用功能，以及最近一次后台操作（启动/停止/部署）的进度。",
            EmptySchema(),
            (_, _) => StatusAsync()),

        new McpToolDefinition(
            "ayakaleaf_start",
            "启动 Ayakaleaf 服务栈（MongoDB → Redis → Overleaf）。异步执行：调用后立即返回，" +
            "用 ayakaleaf_status 轮询进度。可用 wait_seconds 等待最多 N 秒（默认 0 不等待）。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["wait_seconds"] = new JsonObject
                    {
                        ["type"] = "integer",
                        ["minimum"] = 0,
                        ["maximum"] = 600,
                        ["description"] = "最多等待操作结束的秒数，0 表示立即返回。",
                    },
                },
            },
            (args, ct) => StartAsync(args, ct)),

        new McpToolDefinition(
            "ayakaleaf_stop",
            "停止 Ayakaleaf 服务栈（容器保留，数据卷不受影响；可重新启动）。异步执行，规则同 ayakaleaf_start。",
            WaitSchema(),
            (args, ct) => StopAsync(args, ct)),

        new McpToolDefinition(
            "ayakaleaf_deploy",
            "部署内嵌运行时：加载镜像（幂等）、创建数据卷与服务网络。耗时可达数分钟，异步执行，" +
            "用 ayakaleaf_status 轮询进度。服务已部署时一般无需调用。",
            WaitSchema(),
            (args, ct) => DeployAsync(args, ct)),

        new McpToolDefinition(
            "ayakaleaf_logs",
            "读取服务容器日志尾部（overleaf / mongo / redis / git-bridge）。用于排查启动失败、编译问题等。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["container"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["enum"] = new JsonArray(
                            AyakaleafService.OverleafContainer,
                            AyakaleafService.MongoContainer,
                            AyakaleafService.RedisContainer,
                            AyakaleafService.GitBridgeContainer),
                        ["description"] = "容器名，默认 overleaf。",
                    },
                    ["tail"] = new JsonObject
                    {
                        ["type"] = "integer",
                        ["minimum"] = 1,
                        ["maximum"] = 500,
                        ["description"] = "返回的末尾行数，默认 120。",
                    },
                },
            },
            (args, ct) => LogsAsync(args, ct)),

        new McpToolDefinition(
            "overleaf_list_projects",
            "列出当前启动器本地用户可访问的 Overleaf 项目（id、名称、最近更新时间、项目 MCP 地址）。" +
            "如需一步获取服务状态、默认项目与文件树概要，请优先使用 overleaf_context；需要服务栈正在运行。",
            EmptySchema(),
            (_, ct) => ListProjectsAsync(ct)),

        new McpToolDefinition(
            "overleaf_mcp_endpoint",
            "返回指定项目的 Overleaf 原生 MCP 端点地址与鉴权方式。仅在需要 git 操作或评论 / 项目设置等原生增强能力时连接；" +
            "文件读写与编译请直接用本服务的 overleaf_* 工具即可（无需个人访问令牌）。该端点需启用 Git-Bridge。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["project_id"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "24 位十六进制项目标识（overleaf_list_projects 返回的 id）。",
                    },
                },
                ["required"] = new JsonArray("project_id"),
            },
            (args, _) => Task.FromResult(McpEndpoint(args))),

        new McpToolDefinition(
            "overleaf_context",
            "一步获取全量上下文：服务运行状态、站点地址、默认项目、其文件树有界概要、其余项目摘要与快速上手说明。" +
            "Agent 连接后应首先调用本工具；服务未运行时返回启动指引（非裸错误）。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["project_id"] = ProjectIdProperty("可选：查看指定项目的文件树概要；省略则使用设置页选中的默认项目。"),
                },
            },
            (args, ct) => ContextAsync(args, ct)),

        new McpToolDefinition(
            "overleaf_list_files",
            "列出项目文件树（相对路径 + 类型 doc/file）。project_id 可省略，缺省作用于设置页选中的默认项目。" +
            "需要服务运行中；所有内容操作都会校验项目归属于当前本地用户。",
            ProjectIdOnlySchema(),
            (args, ct) => ListFilesAsync(args, ct)),

        new McpToolDefinition(
            "overleaf_read_file",
            "读取项目中的文本文档全文（如 .tex / .bib / .sty）。二进制文件仅返回元数据与「不回传内容」的说明。" +
            "project_id 可省略（默认项目）。读取失败时自动回退项目整包下载通道。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["project_id"] = ProjectIdProperty("可选：24 位十六进制项目标识；省略则作用于默认项目。"),
                    ["path"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "项目内相对路径（如 main.tex 或 sections/intro.tex；可先调用 overleaf_list_files）。",
                    },
                },
                ["required"] = new JsonArray("path"),
            },
            (args, ct) => ReadFileAsync(args, ct)),

        new McpToolDefinition(
            "overleaf_write_file",
            "把文本内容整文件写回项目：既有文本文档走编辑器保存同通道、整文件替换（『最后写入者胜』），" +
            "工作台与在线协作者数秒内实时可见；未知路径将新建文件并自动创建父目录。" +
            "project_id 可省略（默认项目）。注意：仅需局部修改时请改用 overleaf_edit_file" +
            "（只传搜索/替换片段，无需整文件内容，带读回校验）；" +
            "不提供删除工具（删除/重命名请在 Overleaf 工作台操作）；" +
            "已存在的二进制文件不会被文本覆盖（会被明确拒绝）；图片 / PDF 等二进制文件请用 overleaf_upload_file 上传。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["project_id"] = ProjectIdProperty("可选：24 位十六进制项目标识；省略则作用于默认项目。"),
                    ["path"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "项目内相对路径（如 main.tex 或 new/chapter.tex）。",
                    },
                    ["content"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "完整文件内容（整文件替换，不做增量合并）。",
                    },
                },
                ["required"] = new JsonArray("path", "content"),
            },
            (args, ct) => WriteFileAsync(args, ct)),

        new McpToolDefinition(
            "overleaf_edit_file",
            "对项目内既有文本文档做精准局部修改：只需提交变更片段（搜索/替换对），无需读取或传输整个文件。" +
            "补丁按顺序在内存中应用，任一补丁无法唯一命中则整体失败、不写入任何变更（全或无）；" +
            "写入后自动读回校验，与编辑器保存同通道，工作台与在线协作者数秒内实时可见。" +
            "project_id 可省略（默认项目）。新建文件请用 overleaf_write_file；图片 / PDF 等二进制文件请用 overleaf_upload_file。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["project_id"] = ProjectIdProperty("可选：24 位十六进制项目标识；省略则作用于默认项目。"),
                    ["path"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "项目内相对路径（如 main.tex 或 sections/intro.tex），必须已存在。",
                    },
                    ["edits"] = new JsonObject
                    {
                        ["type"] = "array",
                        ["minItems"] = 1,
                        ["description"] = "按顺序应用的补丁列表；任一条失败则整体不写入（全或无）。",
                        ["items"] = new JsonObject
                        {
                            ["type"] = "object",
                            ["properties"] = new JsonObject
                            {
                                ["old_string"] = new JsonObject
                                {
                                    ["type"] = "string",
                                    ["description"] = "待查找文本；默认必须恰好命中一次（多处命中需扩大上下文或设置 replace_all）。",
                                },
                                ["new_string"] = new JsonObject
                                {
                                    ["type"] = "string",
                                    ["description"] = "替换文本；可为空字符串（删除片段）；与 old_string 相同则跳过该条。",
                                },
                                ["replace_all"] = new JsonObject
                                {
                                    ["type"] = "boolean",
                                    ["description"] = "默认 false；true 时替换全部命中。",
                                },
                            },
                            ["required"] = new JsonArray("old_string", "new_string"),
                        },
                    },
                },
                ["required"] = new JsonArray("path", "edits"),
            },
            (args, ct) => EditFileAsync(args, ct)),

        new McpToolDefinition(
            "overleaf_upload_file",
            "上传本机文件到 Overleaf 项目（图片 / PDF 等二进制文件的主要写入通道，也可上传其他非文本类型）。" +
            "从本机绝对路径读取文件并经 Overleaf 上传接口写入项目，父目录自动创建，工作台与在线协作者数秒内可见。" +
            "目标路径已存在同名文件时会被拒绝（上传接口不支持覆盖：请先在 Overleaf 工作台删除原文件，或更换目标路径）。" +
            "project_id 可省略（默认项目）；文本类文件（.tex/.bib/.md 等）请改用 overleaf_write_file，保证与编辑器同通道。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["project_id"] = ProjectIdProperty("可选：24 位十六进制项目标识；省略则作用于默认项目。"),
                    ["local_path"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "本机文件的绝对路径（如 C:\\Users\\me\\pictures\\plot.png），文件必须存在。",
                    },
                    ["path"] = new JsonObject
                    {
                        ["type"] = "string",
                        ["description"] = "可选：项目内目标相对路径（含文件名，如 figures/plot.png）；省略则使用本机文件的文件名。",
                    },
                },
                ["required"] = new JsonArray("local_path"),
            },
            (args, ct) => UploadLocalFileAsync(args, ct)),

        new McpToolDefinition(
            "overleaf_compile",
            "触发项目编译并返回状态与日志尾部（≤120 行，成功失败均返回）。" +
            "include_pdf=true 且编译成功时，会把 PDF 保存为本机文件并返回其绝对路径；编译失败不产出 PDF。" +
            "project_id 可省略（默认项目）。编译同步等待，最长约 180 秒。",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["project_id"] = ProjectIdProperty("可选：24 位十六进制项目标识；省略则作用于默认项目。"),
                    ["include_pdf"] = new JsonObject
                    {
                        ["type"] = "boolean",
                        ["description"] = "为 true 且编译成功时取回 PDF 产物并返回本机绝对路径，默认 false。",
                    },
                },
            },
            (args, ct) => CompileAsync(args, ct)),
    };

    private static JsonObject EmptySchema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject(),
    };

    private static JsonObject WaitSchema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["wait_seconds"] = new JsonObject
            {
                ["type"] = "integer",
                ["minimum"] = 0,
                ["maximum"] = 600,
                ["description"] = "最多等待操作结束的秒数，0 表示立即返回。",
            },
        },
    };

    // ---------------- 服务管理 ----------------

    private static async Task<McpToolResult> StatusAsync()
    {
        var cfg = Config.Ayakaleaf;
        var running = await AyakaleafService.ProbeAsync().ConfigureAwait(false);
        var containers = await AyakaleafService.GetContainersAsync().ConfigureAwait(false);
        var (opState, opTitle, opProgress, opError) = AgentOperationRunner.Snapshot();

        var payload = new JsonObject
        {
            ["deployed"] = cfg.Deployed,
            ["running"] = running,
            ["siteUrl"] = AyakaleafService.BaseUrl,
            ["sitePort"] = cfg.Port,
            ["languagePorts"] = new JsonArray(
                AyakaleafService.GetEnabledLanguages()
                    .Select((_, i) => (JsonNode)(cfg.Port + i))
                    .ToArray()),
            ["mcpEndpoint"] = AgentMcpHost.EndpointUrl,
            ["gitBridgeEnabled"] = cfg.EnableGitBridge,
            ["features"] = new JsonArray(
                AyakaleafService.GetEnabledFeatureNames()
                    .Select(n => (JsonNode?)JsonValue.Create(n))
                    .ToArray()),
            ["containers"] = new JsonArray(containers.Select(c => (JsonNode?)new JsonObject
            {
                ["name"] = c.Name,
                ["image"] = c.Image,
                ["status"] = c.Status,
            }).ToArray()),
            ["operation"] = new JsonObject
            {
                ["state"] = opState,
                ["title"] = opTitle,
                ["progress"] = opProgress,
                ["error"] = opError,
            },
        };
        return McpToolResult.Ok(payload.ToJsonString());
    }

    private static async Task<McpToolResult> StartAsync(JsonObject? args, CancellationToken ct)
    {
        if (!Config.Ayakaleaf.Deployed)
            return McpToolResult.Fail("运行时尚未部署，请先调用 ayakaleaf_deploy 完成部署。");
        if (await AyakaleafService.ProbeAsync().ConfigureAwait(false))
            return McpToolResult.Ok("服务已在运行。");

        var started = AgentOperationRunner.TryStart("启动服务",
            progress => AyakaleafService.StartAsync(progress, CancellationToken.None));
        if (!started)
            return McpToolResult.Fail("已有服务操作正在进行中，请先用 ayakaleaf_status 查看进度。");
        return await AwaitIfRequested(args, ct).ConfigureAwait(false);
    }

    private static async Task<McpToolResult> StopAsync(JsonObject? args, CancellationToken ct)
    {
        var started = AgentOperationRunner.TryStart("停止服务",
            progress => AyakaleafService.StopAsync(progress, CancellationToken.None));
        if (!started)
            return McpToolResult.Fail("已有服务操作正在进行中，请先用 ayakaleaf_status 查看进度。");
        return await AwaitIfRequested(args, ct).ConfigureAwait(false);
    }

    private static async Task<McpToolResult> DeployAsync(JsonObject? args, CancellationToken ct)
    {
        var started = AgentOperationRunner.TryStart("部署运行时",
            progress => AyakaleafService.DeployAsync(progress, CancellationToken.None));
        if (!started)
            return McpToolResult.Fail("已有服务操作正在进行中，请先用 ayakaleaf_status 查看进度。");
        return await AwaitIfRequested(args, ct).ConfigureAwait(false);
    }

    /// <summary>异步操作已启动：按 wait_seconds 决定是否等待，返回统一的进度摘要。</summary>
    private static async Task<McpToolResult> AwaitIfRequested(JsonObject? args, CancellationToken ct)
    {
        var waitSeconds = GetInt(args, "wait_seconds", 0, 0, 600);
        if (waitSeconds > 0)
            await AgentOperationRunner.WaitAsync(TimeSpan.FromSeconds(waitSeconds), ct).ConfigureAwait(false);

        var (state, title, progress, error) = AgentOperationRunner.Snapshot();
        var text = $"操作「{title}」当前状态：{state}。";
        if (!string.IsNullOrEmpty(progress)) text += "\n进度：" + progress;
        if (state == "failed") text += "\n错误：" + error;
        text += "\n可用 ayakaleaf_status 继续查询。";
        return McpToolResult.Ok(text);
    }

    private static async Task<McpToolResult> LogsAsync(JsonObject? args, CancellationToken ct)
    {
        var container = GetString(args, "container") ?? AyakaleafService.OverleafContainer;
        if (!LogContainers.Contains(container, StringComparer.Ordinal))
            return McpToolResult.Fail("未知容器：请使用 overleaf / mongo / redis / git-bridge。");
        var tail = GetInt(args, "tail", 120, 1, 500);

        var text = await AyakaleafService.GetLogsAsync(tail, container).ConfigureAwait(false);
        text = Redact(text);
        return McpToolResult.Ok($"[{container} 最近 {tail} 行]\n{text}");
    }

    // ---------------- 项目发现 ----------------

    private static async Task<McpToolResult> ListProjectsAsync(CancellationToken ct)
    {
        try
        {
            var projects = await OverleafProjectCatalog.ListAsync(ct).ConfigureAwait(false);
            var payload = new JsonArray(projects.Select(p => (JsonNode?)new JsonObject
            {
                ["id"] = p.Id,
                ["name"] = p.Name,
                ["lastUpdated"] = p.LastUpdated,
                ["mcpEndpoint"] = $"{AyakaleafService.BaseUrl}/project/{p.Id}/mcp",
            }).ToArray());
            return McpToolResult.Ok(payload.ToJsonString());
        }
        catch (InvalidOperationException ex)
        {
            return McpToolResult.Fail(ex.Message);
        }
    }

    private static McpToolResult McpEndpoint(JsonObject? args)
    {
        var projectId = GetString(args, "project_id") ?? "";
        if (!ProjectIdRegex().IsMatch(projectId))
            return McpToolResult.Fail("project_id 必须是 24 位十六进制项目标识（可从 overleaf_list_projects 获取）。");
        if (!Config.Ayakaleaf.EnableGitBridge)
            return McpToolResult.Fail(
                "Overleaf MCP 需要启用 Git-Bridge（设置 → Ayakaleaf → Git-Bridge），并重启服务后才能访问。");

        var payload = new JsonObject
        {
            ["projectId"] = projectId,
            ["url"] = $"{AyakaleafService.BaseUrl}/project/{projectId}/mcp",
            ["authorization"] = "Bearer <Overleaf 个人访问令牌>",
            ["note"] = "令牌可在启动器『设置 → Ayakaleaf → AI Agent 接入』中一键生成并复制完整客户端配置；" +
                       "也可在 Overleaf「账号设置 → Git 集成」自行创建。",
        };
        return McpToolResult.Ok(payload.ToJsonString());
    }

    // ---------------- 项目内容（MCP 直连直写 / 编译） ----------------

    private static JsonObject ProjectIdProperty(string description) => new()
    {
        ["type"] = "string",
        ["description"] = description,
    };

    private static JsonObject ProjectIdOnlySchema() => new()
    {
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["project_id"] = ProjectIdProperty("可选：24 位十六进制项目标识；省略则作用于默认项目。"),
        },
    };

    /// <summary>
    /// 解析目标项目：显式 project_id（24 位十六进制校验）→ 配置默认项目 → 指引用错误（无副作用）。
    /// </summary>
    private static (string? Id, string? Error) ResolveProjectId(JsonObject? args)
    {
        var explicitId = GetString(args, "project_id")?.Trim();
        if (!string.IsNullOrEmpty(explicitId))
        {
            if (!ProjectIdRegex().IsMatch(explicitId))
                return (null, "project_id 必须是 24 位十六进制项目标识（可从 overleaf_context 或 overleaf_list_projects 获取）。");
            return (explicitId, null);
        }

        var defaultId = (Config.Ayakaleaf.McpDefaultProjectId ?? "").Trim();
        if (!string.IsNullOrEmpty(defaultId) && ProjectIdRegex().IsMatch(defaultId))
            return (defaultId, null);

        return (null,
            "未指定 project_id，且设置页尚未选择默认项目。请二选一：\n" +
            "1) 调用 overleaf_context / overleaf_list_projects 查看项目后，在启动器「设置 → Ayakaleaf → AI Agent 接入（MCP）→ 项目」选择一个默认项目；\n" +
            "2) 在本次调用中显式传入 project_id（24 位十六进制标识）。");
    }

    /// <summary>服务未运行时返回启动指引（isError）；运行中返回 null。</summary>
    private static async Task<McpToolResult?> EnsureServiceRunningOrFailAsync(CancellationToken ct)
    {
        if (await OverleafProjectContentService.IsServiceRunningAsync(ct).ConfigureAwait(false))
            return null;
        return McpToolResult.Fail(OverleafProjectContentService.ServiceOfflineGuidance);
    }

    private static async Task<McpToolResult> ListFilesAsync(JsonObject? args, CancellationToken ct)
    {
        var offline = await EnsureServiceRunningOrFailAsync(ct).ConfigureAwait(false);
        if (offline is not null) return offline;

        var (id, error) = ResolveProjectId(args);
        if (id is null) return McpToolResult.Fail(error!);

        try
        {
            await OverleafProjectContentService.EnsureProjectAccessAsync(id, ct).ConfigureAwait(false);
            var tree = await OverleafProjectContentService.GetProjectTreeAsync(id, ct).ConfigureAwait(false);
            if (tree is null) return McpToolResult.Fail($"项目 {id} 不存在或无法读取文件树。");

            var entries = new List<(string Path, string Kind)>();
            entries.AddRange(tree.Docs.Keys.Select(p => (Path: p, Kind: "doc")));
            entries.AddRange(tree.Files.Keys.Select(p => (Path: p, Kind: "file")));
            entries.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

            var payload = new JsonArray(entries.Select(e => (JsonNode?)new JsonObject
            {
                ["path"] = e.Path,
                ["kind"] = e.Kind,
            }).ToArray());
            return McpToolResult.Ok(payload.ToJsonString());
        }
        catch (Exception ex)
        {
            return McpToolResult.Fail(ex.Message);
        }
    }

    private static async Task<McpToolResult> ReadFileAsync(JsonObject? args, CancellationToken ct)
    {
        var offline = await EnsureServiceRunningOrFailAsync(ct).ConfigureAwait(false);
        if (offline is not null) return offline;

        var (id, error) = ResolveProjectId(args);
        if (id is null) return McpToolResult.Fail(error!);

        var path = OverleafProjectContentService.NormalizeProjectPath(GetString(args, "path"));
        if (string.IsNullOrEmpty(path))
            return McpToolResult.Fail("path 不能为空，且必须是项目内相对路径（如 main.tex）。");

        try
        {
            await OverleafProjectContentService.EnsureProjectAccessAsync(id, ct).ConfigureAwait(false);
            var tree = await OverleafProjectContentService.GetProjectTreeAsync(id, ct).ConfigureAwait(false);
            if (tree is null) return McpToolResult.Fail($"项目 {id} 不存在或无法读取文件树。");

            if (tree.Docs.TryGetValue(path, out var docId))
            {
                try
                {
                    var content = await OverleafProjectContentService.ReadDocAsync(id, docId, ct).ConfigureAwait(false);
                    return McpToolResult.Ok(content);
                }
                catch (Exception)
                {
                    // 读取通道失败：回退项目整包下载解包读取
                    var fallback = await OverleafProjectContentService
                        .ReadProjectFileTextAsync(id, path, ct).ConfigureAwait(false);
                    if (fallback is not null) return McpToolResult.Ok(fallback);
                    return McpToolResult.Fail(
                        $"读取文档「{path}」失败：文档读取通道与回退通道均不可用，请重试或查看服务日志。");
                }
            }

            if (tree.Files.ContainsKey(path))
            {
                var size = await OverleafProjectContentService.TryGetFileSizeAsync(id, path, ct).ConfigureAwait(false);
                var meta = new JsonObject
                {
                    ["path"] = path,
                    ["kind"] = "file",
                    ["binary"] = true,
                    ["sizeBytes"] = size.HasValue ? (JsonNode?)JsonValue.Create(size.Value) : null,
                    ["note"] = "这是二进制文件（如图片 / PDF），不通过本工具回传内容；请在工作台查看或下载。",
                };
                return McpToolResult.Ok(meta.ToJsonString());
            }

            return McpToolResult.Fail($"项目内不存在文件「{path}」。可先调用 overleaf_list_files 查看准确路径。");
        }
        catch (Exception ex)
        {
            return McpToolResult.Fail(ex.Message);
        }
    }

    private static async Task<McpToolResult> WriteFileAsync(JsonObject? args, CancellationToken ct)
    {
        var offline = await EnsureServiceRunningOrFailAsync(ct).ConfigureAwait(false);
        if (offline is not null) return offline;

        var (id, error) = ResolveProjectId(args);
        if (id is null) return McpToolResult.Fail(error!);

        var path = OverleafProjectContentService.NormalizeProjectPath(GetString(args, "path"));
        if (string.IsNullOrEmpty(path))
            return McpToolResult.Fail("path 不能为空，且必须是项目内相对路径（如 main.tex）。");
        var content = GetString(args, "content");
        if (content is null)
            return McpToolResult.Fail("content 不能为空（整文件替换，请提供完整文件内容）。");

        try
        {
            await OverleafProjectContentService.EnsureProjectAccessAsync(id, ct).ConfigureAwait(false);
            var tree = await OverleafProjectContentService.GetProjectTreeAsync(id, ct).ConfigureAwait(false);
            if (tree is null) return McpToolResult.Fail($"项目 {id} 不存在或无法读取文件树。");

            if (tree.Docs.TryGetValue(path, out var docId))
            {
                await OverleafProjectContentService.WriteDocAsync(id, docId, content, ct: ct).ConfigureAwait(false);
                return McpToolResult.Ok(WriteConfirmation(path, "已写入既有文本文档"));
            }

            if (tree.Files.ContainsKey(path))
                return McpToolResult.Fail(
                    $"目标路径「{path}」已存在二进制文件，无法以文本方式覆盖。" +
                    "如需替换：请先在 Overleaf 工作台删除该文件，再用 overleaf_upload_file 上传新文件；" +
                    "或直接用 overleaf_upload_file 上传到新路径。");

            if (!OverleafProjectContentService.IsDocFile(path))
                return McpToolResult.Fail(
                    $"「{path}」不是受支持的文本文件类型，无法新建。本工具仅创建文本文档（.tex/.bib/.sty/.md 等）；" +
                    "图片 / PDF 等二进制文件请用 overleaf_upload_file 从本机路径上传。");

            var sid = await OverleafProjectContentService.LoginSessionAsync(ct).ConfigureAwait(false);
            var csrf = await OverleafProjectContentService.GetSessionCsrfAsync(sid, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(csrf))
                return McpToolResult.Fail("获取会话令牌失败：服务未就绪或会话已失效，请重启服务后重试。");

            var bytes = Encoding.UTF8.GetBytes(content);
            await OverleafProjectContentService.UploadFileAsync(
                sid, csrf, id, tree.RootFolderId, path, bytes, ct).ConfigureAwait(false);
            return McpToolResult.Ok(WriteConfirmation(path, "已新建文件（父目录自动创建）"));
        }
        catch (Exception ex)
        {
            return McpToolResult.Fail(ex.Message);
        }
    }

    private static string WriteConfirmation(string path, string action)
    {
        return action + "：" + path + "\n" +
               "写入与编辑器保存同通道，工作台与在线协作者数秒内可见；语义为整文件替换『最后写入者胜』。" +
               "如需删除或重命名文件，请在 Overleaf 工作台操作（本服务不提供删除工具）。";
    }

    private static async Task<McpToolResult> EditFileAsync(JsonObject? args, CancellationToken ct)
    {
        var offline = await EnsureServiceRunningOrFailAsync(ct).ConfigureAwait(false);
        if (offline is not null) return offline;

        var (id, error) = ResolveProjectId(args);
        if (id is null) return McpToolResult.Fail(error!);

        var path = OverleafProjectContentService.NormalizeProjectPath(GetString(args, "path"));
        if (string.IsNullOrEmpty(path))
            return McpToolResult.Fail("path 不能为空，且必须是项目内相对路径（如 main.tex）。");

        if (args?["edits"] is not JsonArray editItems || editItems.Count == 0)
            return McpToolResult.Fail("edits 不能为空：请提供至少一条 {old_string, new_string} 补丁。");

        // 先解析并校验全部补丁：格式错误在读取文档前即失败（无副作用）
        var edits = new List<(string OldString, string NewString, bool ReplaceAll)>(editItems.Count);
        for (var i = 0; i < editItems.Count; i++)
        {
            if (editItems[i] is not JsonObject item)
                return McpToolResult.Fail($"第 {i + 1} 条补丁格式错误：必须是包含 old_string / new_string 的对象。");
            var oldString = GetString(item, "old_string");
            var newString = GetString(item, "new_string");
            if (string.IsNullOrEmpty(oldString))
                return McpToolResult.Fail(
                    $"第 {i + 1} 条补丁的 old_string 缺失或为空：局部修改必须提供待查找文本；整文件重写请用 overleaf_write_file。");
            if (newString is null)
                return McpToolResult.Fail($"第 {i + 1} 条补丁缺少 new_string（删除片段可传空字符串，但不能缺省）。");
            // 客户端可能以 CRLF 提交补丁：与文档一并归一化为 LF 后再匹配
            edits.Add((
                oldString.Replace("\r\n", "\n", StringComparison.Ordinal),
                newString.Replace("\r\n", "\n", StringComparison.Ordinal),
                GetBool(item, "replace_all", false)));
        }

        try
        {
            await OverleafProjectContentService.EnsureProjectAccessAsync(id, ct).ConfigureAwait(false);
            var tree = await OverleafProjectContentService.GetProjectTreeAsync(id, ct).ConfigureAwait(false);
            if (tree is null) return McpToolResult.Fail($"项目 {id} 不存在或无法读取文件树。");

            if (!tree.Docs.TryGetValue(path, out var docId))
            {
                if (tree.Files.ContainsKey(path))
                    return McpToolResult.Fail(
                        $"「{path}」是二进制文件（如图片 / PDF），不支持文本编辑。" +
                        "如需替换：请先在 Overleaf 工作台删除该文件，再用 overleaf_upload_file 上传新文件。");
                return McpToolResult.Fail(
                    $"项目内不存在文件「{path}」，无法编辑。可先调用 overleaf_list_files 查看准确路径；" +
                    "如需新建文件请用 overleaf_write_file 写入完整内容。");
            }

            // 读取当前内容：主通道失败时回退项目整包读取（同 overleaf_read_file）
            string content;
            try
            {
                content = await OverleafProjectContentService.ReadDocAsync(id, docId, ct).ConfigureAwait(false);
            }
            catch (Exception)
            {
                var fallback = await OverleafProjectContentService
                    .ReadProjectFileTextAsync(id, path, ct).ConfigureAwait(false);
                if (fallback is null)
                    return McpToolResult.Fail(
                        $"读取文档「{path}」失败：文档读取通道与回退通道均不可用，请重试或查看服务日志。");
                content = fallback;
            }
            content = content.Replace("\r\n", "\n", StringComparison.Ordinal);

            // 依序在内存副本上应用补丁：任一条失败立即返回，不写入任何变更（全或无）
            var appliedCount = 0;
            var skippedCount = 0;
            var replacementCount = 0;
            var working = content;
            for (var i = 0; i < edits.Count; i++)
            {
                var (oldString, newString, replaceAll) = edits[i];
                if (oldString == newString)
                {
                    skippedCount++;
                    continue;
                }
                var hits = CountOccurrences(working, oldString);
                if (hits == 0)
                    return McpToolResult.Fail(
                        $"第 {i + 1} 条补丁未在「{path}」中找到待修改内容（old_string 零命中）。" +
                        "文档可能已发生变化：请调用 overleaf_read_file 获取最新内容后重试。本次未写入任何变更。");
                if (hits > 1 && !replaceAll)
                    return McpToolResult.Fail(
                        $"第 {i + 1} 条补丁的 old_string 匹配到 {hits} 处，无法确定修改位置。" +
                        "请扩大 old_string 的上下文使其唯一命中，或设置 replace_all=true 替换全部。本次未写入任何变更。");
                working = working.Replace(oldString, newString, StringComparison.Ordinal);
                appliedCount++;
                replacementCount += replaceAll ? hits : 1;
            }

            if (working == content)
            {
                var noChange = new JsonObject
                {
                    ["path"] = path,
                    ["appliedEdits"] = 0,
                    ["skippedEdits"] = skippedCount,
                    ["changed"] = false,
                    ["note"] = "所有补丁均为同值替换（old_string == new_string），文档内容无变化，未触发写入。",
                };
                return McpToolResult.Ok(noChange.ToJsonString());
            }

            var originalLength = content.Length;
            await OverleafProjectContentService.WriteDocAsync(id, docId, working, ct: ct).ConfigureAwait(false);

            // 读回校验：捕获写入前后的并发修改
            string verified;
            try
            {
                verified = await OverleafProjectContentService.ReadDocAsync(id, docId, ct).ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                return McpToolResult.Fail(
                    $"已写入「{path}」，但读回校验失败（{ex.Message}）。请调用 overleaf_read_file 确认最终内容。");
            }
            if (verified.Replace("\r\n", "\n", StringComparison.Ordinal) != working)
                return McpToolResult.Fail(
                    $"写入「{path}」后读回校验失败：文档内容在写入后再次发生变化，可能存在并发修改。" +
                    "请调用 overleaf_read_file 获取最新内容，确认是否需要重新应用补丁。");

            var payload = new JsonObject
            {
                ["path"] = path,
                ["appliedEdits"] = appliedCount,
                ["skippedEdits"] = skippedCount,
                ["replacements"] = replacementCount,
                ["lengthChange"] = working.Length - originalLength,
                ["note"] = "已按补丁局部修改并读回校验通过；写入与编辑器保存同通道，工作台与在线协作者数秒内可见。",
            };
            return McpToolResult.Ok(payload.ToJsonString());
        }
        catch (Exception ex)
        {
            return McpToolResult.Fail(ex.Message);
        }
    }

    /// <summary>统计子串出现次数（区分大小写，不重叠）。</summary>
    private static int CountOccurrences(string haystack, string needle)
    {
        var count = 0;
        var index = 0;
        while ((index = haystack.IndexOf(needle, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += needle.Length;
        }
        return count;
    }

    private static async Task<McpToolResult> UploadLocalFileAsync(JsonObject? args, CancellationToken ct)
    {
        var offline = await EnsureServiceRunningOrFailAsync(ct).ConfigureAwait(false);
        if (offline is not null) return offline;

        var (id, error) = ResolveProjectId(args);
        if (id is null) return McpToolResult.Fail(error!);

        var localPath = GetString(args, "local_path")?.Trim().Trim('"');
        if (string.IsNullOrEmpty(localPath))
            return McpToolResult.Fail("local_path 不能为空：请提供本机文件的绝对路径。");
        localPath = Path.GetFullPath(localPath);
        if (!File.Exists(localPath))
            return McpToolResult.Fail($"本机文件不存在：「{localPath}」（需为启动器同机可访问的绝对路径）。");
        if (Directory.Exists(localPath))
            return McpToolResult.Fail($"「{localPath}」是目录而非文件，请提供具体文件路径。");

        var explicitPath = GetString(args, "path");
        var targetPath = OverleafProjectContentService.NormalizeProjectPath(
            string.IsNullOrWhiteSpace(explicitPath) ? Path.GetFileName(localPath) : explicitPath);
        if (string.IsNullOrEmpty(targetPath))
            return McpToolResult.Fail(
                "目标路径不合法：必须是项目内相对路径（如 figures/plot.png），不能包含 ..、盘符或非法字符。");

        if (OverleafProjectContentService.IsDocFile(targetPath))
            return McpToolResult.Fail(
                $"「{targetPath}」是文本类文件。文本请改用 overleaf_write_file 写入（与编辑器同通道、可整文件更新），" +
                "本工具仅用于图片 / PDF 等二进制文件。");

        try
        {
            await OverleafProjectContentService.EnsureProjectAccessAsync(id, ct).ConfigureAwait(false);
            var tree = await OverleafProjectContentService.GetProjectTreeAsync(id, ct).ConfigureAwait(false);
            if (tree is null) return McpToolResult.Fail($"项目 {id} 不存在或无法读取文件树。");

            if (tree.Docs.ContainsKey(targetPath))
                return McpToolResult.Fail(
                    $"项目内已存在同名文本文档「{targetPath}」。请更换目标路径，或先在 Overleaf 工作台删除该文档。");
            if (tree.Files.ContainsKey(targetPath))
                return McpToolResult.Fail(
                    $"项目内已存在同名二进制文件「{targetPath}」。Overleaf 上传接口不支持覆盖：" +
                    "请先在 Overleaf 工作台删除该文件后重新上传，或在 path 参数中指定其他目标路径。");

            var size = new FileInfo(localPath).Length;
            var sid = await OverleafProjectContentService.LoginSessionAsync(ct).ConfigureAwait(false);
            var csrf = await OverleafProjectContentService.GetSessionCsrfAsync(sid, ct).ConfigureAwait(false);
            if (string.IsNullOrEmpty(csrf))
                return McpToolResult.Fail("获取会话令牌失败：服务未就绪或会话已失效，请重启服务后重试。");

            await OverleafProjectContentService.UploadFileFromPathAsync(
                sid, csrf, id, tree.RootFolderId, targetPath, localPath, ct).ConfigureAwait(false);

            var payload = new JsonObject
            {
                ["path"] = targetPath,
                ["sizeBytes"] = size,
                ["note"] = "已上传（新建文件，父目录自动创建）；工作台与在线协作者数秒内可见。",
            };

            // 图片类给出可直接使用的 includegraphics 片段（路径省略扩展名，由编译器自行解析）
            var extension = Path.GetExtension(targetPath).ToLowerInvariant();
            if (extension is ".png" or ".jpg" or ".jpeg" or ".pdf" or ".eps")
            {
                var noExt = targetPath[..^extension.Length];
                payload["latexHint"] = $"\\includegraphics[width=0.8\\linewidth]{{{noExt}}}";
            }
            return McpToolResult.Ok(payload.ToJsonString());
        }
        catch (Exception ex)
        {
            return McpToolResult.Fail(ex.Message);
        }
    }

    private static async Task<McpToolResult> CompileAsync(JsonObject? args, CancellationToken ct)
    {
        var offline = await EnsureServiceRunningOrFailAsync(ct).ConfigureAwait(false);
        if (offline is not null) return offline;

        var (id, error) = ResolveProjectId(args);
        if (id is null) return McpToolResult.Fail(error!);
        var includePdf = GetBool(args, "include_pdf", false);

        try
        {
            await OverleafProjectContentService.EnsureProjectAccessAsync(id, ct).ConfigureAwait(false);
            var result = await OverleafProjectContentService.CompileAsync(id, ct).ConfigureAwait(false);

            var outputs = result.OutputFiles.Select(f => (JsonNode?)new JsonObject
            {
                ["path"] = f.Path,
                ["type"] = f.Type,
                ["url"] = f.Url,
            }).ToArray();

            string? logTail = null;
            string? pdfPath = null;

            // 日志尾部：成功与失败均返回（失败时用于定位错误）
            var log = OverleafProjectContentService.FindOutputFile(result, "log");
            if (log is not null)
            {
                try
                {
                    logTail = await OverleafProjectContentService.ReadLogTailAsync(log, 120, ct).ConfigureAwait(false);
                }
                catch (Exception ex)
                {
                    logTail = "（日志读取失败：" + ex.Message + "）";
                }
            }

            // PDF 仅编译成功时才取回（失败不产出 PDF）
            if (result.IsSuccess && includePdf)
            {
                var pdf = OverleafProjectContentService.FindOutputFile(result, "pdf");
                if (pdf is not null)
                {
                    try
                    {
                        pdfPath = await OverleafProjectContentService
                            .SavePdfOutputAsync(id, pdf, ct).ConfigureAwait(false);
                    }
                    catch (Exception ex)
                    {
                        pdfPath = "（PDF 取回失败：" + ex.Message + "）";
                    }
                }
            }

            var payload = new JsonObject
            {
                ["projectId"] = id,
                ["status"] = string.IsNullOrEmpty(result.Status)
                    ? (result.IsSuccess ? "success" : "unknown")
                    : result.Status,
                ["success"] = result.IsSuccess,
                ["outputFiles"] = new JsonArray(outputs),
                ["logTail"] = logTail,
                ["pdfPath"] = pdfPath,
                ["note"] = result.IsSuccess
                    ? (includePdf
                        ? "编译成功；PDF 已保存为本机文件（见 pdfPath），可直接用文件工具读取。"
                        : "编译成功；如需 PDF，请以 include_pdf=true 重新调用。")
                    : "编译失败：请依据日志尾部定位错误并修改后重试；编译失败不会产出 PDF。",
            };
            return McpToolResult.Ok(payload.ToJsonString());
        }
        catch (Exception ex)
        {
            return McpToolResult.Fail("编译失败：" + ex.Message);
        }
    }

    private static async Task<McpToolResult> ContextAsync(JsonObject? args, CancellationToken ct)
    {
        if (!await OverleafProjectContentService.IsServiceRunningAsync(ct).ConfigureAwait(false))
        {
            var offline = new JsonObject
            {
                ["running"] = false,
                ["siteUrl"] = AyakaleafService.BaseUrl,
                ["guidance"] = OverleafProjectContentService.ServiceOfflineGuidance,
            };
            return McpToolResult.Ok(offline.ToJsonString());
        }

        try
        {
            var projects = await OverleafProjectCatalog.ListAsync(ct).ConfigureAwait(false);
            var (requestedId, _) = ResolveProjectId(args);
            var defaultId = (Config.Ayakaleaf.McpDefaultProjectId ?? "").Trim();
            var targetId = !string.IsNullOrEmpty(requestedId)
                ? requestedId
                : (ProjectIdRegex().IsMatch(defaultId) ? defaultId : null);

            OverleafProjectInfo? target = null;
            if (!string.IsNullOrEmpty(targetId))
                target = projects.FirstOrDefault(
                    p => string.Equals(p.Id, targetId, StringComparison.OrdinalIgnoreCase));

            JsonObject? treeSummary = null;
            string? treeError = null;
            if (target is not null)
            {
                try
                {
                    var tree = await OverleafProjectContentService
                        .GetProjectTreeAsync(target.Id, ct).ConfigureAwait(false);
                    if (tree is not null) treeSummary = BuildTreeSummary(tree);
                }
                catch (Exception ex)
                {
                    treeError = ex.Message;
                }
            }

            var payload = new JsonObject
            {
                ["running"] = true,
                ["siteUrl"] = AyakaleafService.BaseUrl,
                ["defaultProject"] = target is null
                    ? null
                    : new JsonObject
                    {
                        ["id"] = target.Id,
                        ["name"] = target.Name,
                        ["lastUpdated"] = target.LastUpdated,
                    },
                ["projectTreeSummary"] = treeSummary,
                ["projects"] = new JsonArray(projects.Select(p => (JsonNode?)new JsonObject
                {
                    ["id"] = p.Id,
                    ["name"] = p.Name,
                }).ToArray()),
                ["quickStart"] = BuildQuickStart(target is not null),
                ["treeError"] = treeError,
            };
            return McpToolResult.Ok(payload.ToJsonString());
        }
        catch (Exception ex)
        {
            return McpToolResult.Fail(ex.Message);
        }
    }

    /// <summary>文件树有界概要：顶层文件夹计数 + 总计数 + ≤50 条目（完整树由 overleaf_list_files 提供）。</summary>
    private static JsonObject BuildTreeSummary(ProjectTree tree)
    {
        var entries = new List<(string Path, string Kind)>();
        entries.AddRange(tree.Docs.Keys.Select(p => (Path: p, Kind: "doc")));
        entries.AddRange(tree.Files.Keys.Select(p => (Path: p, Kind: "file")));
        entries.Sort((a, b) => string.CompareOrdinal(a.Path, b.Path));

        // 顶层分组计数（根目录直属文件归入 "" 组）
        var groups = new Dictionary<string, (int Docs, int Files)>(StringComparer.OrdinalIgnoreCase);
        foreach (var (path, kind) in entries)
        {
            var slash = path.IndexOf('/');
            var group = slash > 0 ? path[..slash] : "";
            groups.TryGetValue(group, out var counts);
            groups[group] = kind == "doc"
                ? (counts.Docs + 1, counts.Files)
                : (counts.Docs, counts.Files + 1);
        }

        var folderArray = new JsonArray();
        foreach (var kvp in groups.OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase))
        {
            folderArray.Add(new JsonObject
            {
                ["path"] = kvp.Key.Length == 0 ? "(root)" : kvp.Key,
                ["documentCount"] = kvp.Value.Docs,
                ["fileCount"] = kvp.Value.Files,
            });
        }

        var sample = entries.Take(50).Select(e => (JsonNode?)new JsonObject
        {
            ["path"] = e.Path,
            ["kind"] = e.Kind,
        }).ToArray();

        return new JsonObject
        {
            ["rootFolderId"] = tree.RootFolderId,
            ["documentCount"] = tree.Docs.Count,
            ["fileCount"] = tree.Files.Count,
            ["topLevelFolders"] = folderArray,
            ["sample"] = new JsonArray(sample),
            ["truncated"] = entries.Count > 50,
        };
    }

    private static string BuildQuickStart(bool hasDefault)
    {
        var sb = new StringBuilder();
        sb.Append("工作流：overleaf_context（本工具）→ overleaf_list_files / overleaf_read_file → overleaf_edit_file（局部修改，推荐）/ overleaf_write_file（整文件重写 / 新建）→ overleaf_compile。\n");
        sb.Append("project_id 可省略，缺省作用于设置页选中的默认项目。\n");
        if (!hasDefault)
            sb.Append("当前未确定默认项目：请在「设置 → Ayakaleaf → AI Agent 接入（MCP）→ 项目」选择一个默认项目，或在调用时显式传入 project_id。\n");
        sb.Append("写入与编辑器保存同通道，工作台与在线协作者实时可见；overleaf_write_file 为整文件替换『最后写入者胜』，overleaf_edit_file 为精准局部修改（全或无、写后读回校验）。\n");
        sb.Append("图片 / PDF 等二进制文件用 overleaf_upload_file 从本机绝对路径上传（重名会被拒绝）。\n");
        sb.Append("本服务不提供删除工具，删除 / 重命名请在工作台操作。\n");
        sb.Append("服务未运行时先调用 ayakaleaf_start，待状态变为运行中后重试。");
        return sb.ToString();
    }

    // ---------------- 工具函数 ----------------

    private static string? GetString(JsonObject? args, string name)
    {
        var node = args?[name];
        if (node is null) return null;
        try
        {
            return node.GetValue<string>();
        }
        catch
        {
            return null;
        }
    }

    private static int GetInt(JsonObject? args, string name, int fallback, int min, int max)
    {
        var node = args?[name];
        if (node is null) return fallback;
        int value;
        try
        {
            value = node.GetValue<int>();
        }
        catch
        {
            return fallback;
        }
        return Math.Clamp(value, min, max);
    }

    private static bool GetBool(JsonObject? args, string name, bool fallback)
    {
        var node = args?[name];
        if (node is null) return fallback;
        try
        {
            return node.GetValue<bool>();
        }
        catch
        {
            return fallback;
        }
    }

    /// <summary>日志脱敏：替换本机 MCP 令牌与 Overleaf PAT。</summary>
    private static string Redact(string text)
    {
        var mcpToken = (Config.Ayakaleaf.McpToken ?? "").Trim();
        var pat = (Config.Ayakaleaf.OverleafPat ?? "").Trim();
        if (mcpToken.Length >= 8) text = text.Replace(mcpToken, "***", StringComparison.Ordinal);
        if (pat.Length >= 8) text = text.Replace(pat, "***", StringComparison.Ordinal);
        return text;
    }
}
