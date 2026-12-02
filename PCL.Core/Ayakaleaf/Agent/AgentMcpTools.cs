using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>
/// 本机 MCP 工具注册表：Ayakaleaf 服务管理 + Overleaf 项目发现。
/// 项目内容读写由 Overleaf 自带 MCP（每项目一个端点）承担。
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
            "需要服务栈正在运行。",
            EmptySchema(),
            (_, ct) => ListProjectsAsync(ct)),

        new McpToolDefinition(
            "overleaf_mcp_endpoint",
            "返回指定项目的 Overleaf MCP 端点地址与鉴权方式。项目内容读写请连接该端点" +
            "（鉴权：Authorization: Bearer <Overleaf 个人访问令牌>），可在启动器设置页一键生成客户端配置。",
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
