using System.Text.Json;
using System.Text.Json.Nodes;
using PCL.Core.App;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>
/// 生成各 MCP 客户端的接入配置文本（设置页「复制配置」按钮）。
/// 两个服务器：
/// <list type="bullet">
/// <item><c>ayakaleaf</c> —— 本机启动器 MCP（服务管理 + 项目发现），令牌为启动器生成的 Bearer。</item>
/// <item><c>overleaf</c> —— 指定项目的 Overleaf 原生 MCP（文件读写/编译/评论），鉴权用 Overleaf 个人访问令牌。</item>
/// </list>
/// 配置内包含令牌明文：仅复制到用户自己的客户端配置，不要提交到版本库。
/// </summary>
public static class AgentClientConfig
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>启动器 MCP 端点。</summary>
    public static string LauncherEndpoint => $"http://127.0.0.1:{Config.Ayakaleaf.McpPort}/mcp";

    /// <summary>指定项目的 Overleaf MCP 端点。</summary>
    public static string OverleafEndpoint(string projectId) =>
        $"{AyakaleafService.BaseUrl}/project/{projectId}/mcp";

    /// <summary>Claude Code：两条 <c>claude mcp add</c> 命令。</summary>
    public static string ClaudeCommands(string launcherToken, string overleafPat, string projectId)
    {
        return
            "claude mcp add --transport http ayakaleaf \\\n" +
            $"  {LauncherEndpoint} \\\n" +
            $"  --header \"Authorization: Bearer {launcherToken}\"\n\n" +
            "claude mcp add --transport http overleaf \\\n" +
            $"  {OverleafEndpoint(projectId)} \\\n" +
            $"  --header \"Authorization: Bearer {overleafPat}\"";
    }

    /// <summary>DevEco Code（<c>deveco.json</c> 的 <c>mcp</c> 节点，可合并到已有配置）。</summary>
    public static string DevecoJson(string launcherToken, string overleafPat, string projectId)
    {
        var mcp = new JsonObject
        {
            ["ayakaleaf"] = RemoteServer(LauncherEndpoint, launcherToken),
            ["overleaf"] = RemoteServer(OverleafEndpoint(projectId), overleafPat),
        };
        var root = new JsonObject { ["mcp"] = mcp };
        return root.ToJsonString(Indented);
    }

    /// <summary>通用 MCP 客户端（WorkBuddy / Cursor / Cline 等 <c>mcpServers</c> 形态）。</summary>
    public static string GenericJson(string launcherToken, string overleafPat, string projectId)
    {
        var servers = new JsonObject
        {
            ["ayakaleaf"] = new JsonObject
            {
                ["url"] = LauncherEndpoint,
                ["headers"] = new JsonObject { ["Authorization"] = "Bearer " + launcherToken },
            },
            ["overleaf"] = new JsonObject
            {
                ["url"] = OverleafEndpoint(projectId),
                ["headers"] = new JsonObject { ["Authorization"] = "Bearer " + overleafPat },
            },
        };
        var root = new JsonObject { ["mcpServers"] = servers };
        return root.ToJsonString(Indented);
    }

    private static JsonObject RemoteServer(string url, string token) => new()
    {
        ["type"] = "remote",
        ["url"] = url,
        ["headers"] = new JsonObject { ["Authorization"] = "Bearer " + token },
        ["timeout"] = 120000,
    };
}
