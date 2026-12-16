using System.Text.Json;
using System.Text.Json.Nodes;
using PCL.Core.App;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>
/// 生成各 MCP 客户端的接入配置文本（设置页「复制配置」按钮）。
/// 仅包含一个服务器 <c>ayakaleaf</c>：启动器本机 MCP（服务管理 + 项目文件列出/读取/写入/编译），
/// 令牌为启动器生成的 Bearer；不再包含 Overleaf 原生 MCP 第二服务器与个人访问令牌。
/// 配置内包含令牌明文：仅复制到用户自己的客户端配置，不要提交到版本库。
/// </summary>
public static class AgentClientConfig
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    /// <summary>启动器 MCP 端点。</summary>
    public static string LauncherEndpoint => $"http://127.0.0.1:{Config.Ayakaleaf.McpPort}/mcp";

    /// <summary>Claude Code：一条 <c>claude mcp add</c> 命令。</summary>
    public static string ClaudeCommands(string launcherToken)
    {
        return
            "claude mcp add --transport http ayakaleaf \\\n" +
            $"  {LauncherEndpoint} \\\n" +
            $"  --header \"Authorization: Bearer {launcherToken}\"";
    }

    /// <summary>DevEco Code（<c>deveco.json</c> 的 <c>mcp</c> 节点，可合并到已有配置）。</summary>
    public static string DevecoJson(string launcherToken)
    {
        var mcp = new JsonObject
        {
            ["ayakaleaf"] = RemoteServer(LauncherEndpoint, launcherToken),
        };
        var root = new JsonObject { ["mcp"] = mcp };
        return root.ToJsonString(Indented);
    }

    /// <summary>
    /// ZCode（<c>~/.zcode/cli/config.json</c> 的运行配置；MCP 位于 <c>mcp.servers</c>，
    /// 需同时启用 <c>features.mcp</c>，可与既有配置合并）。
    /// </summary>
    public static string ZCodeJson(string launcherToken)
    {
        var servers = new JsonObject
        {
            ["ayakaleaf"] = new JsonObject
            {
                ["type"] = "http",
                ["url"] = LauncherEndpoint,
                ["headers"] = new JsonObject { ["Authorization"] = "Bearer " + launcherToken },
                ["enabled"] = true,
                ["timeoutMs"] = 120000,
            },
        };
        var root = new JsonObject
        {
            ["features"] = new JsonObject { ["mcp"] = true },
            ["mcp"] = new JsonObject { ["servers"] = servers },
        };
        return root.ToJsonString(Indented);
    }

    /// <summary>
    /// WorkBuddy（<c>%USERPROFILE%\.workbuddy\mcp.json</c> 的 <c>mcpServers</c> 节点，
    /// 可与已有服务器合并；实测格式与通用 <c>mcpServers</c> 形态一致）。
    /// </summary>
    public static string WorkBuddyJson(string launcherToken) => McpServersJson(launcherToken);

    /// <summary>
    /// ChatGPT Codex（CLI / IDE）：<c>%USERPROFILE%\.codex\config.toml</c> 追加的 TOML 节
    /// （Codex 配置为 TOML 而非 JSON；<c>http_headers</c> 为 TOML 内联表，实测可承载
    /// Bearer 头，等效 <c>codex mcp add ayakaleaf --url …</c>）。
    /// </summary>
    public static string CodexToml(string launcherToken)
    {
        return
            "[mcp_servers.ayakaleaf]\n" +
            $"url = \"{LauncherEndpoint}\"\n" +
            $"http_headers = {{ \"Authorization\" = \"Bearer {launcherToken}\" }}\n";
    }

    /// <summary>
    /// Google Antigravity（项目级 <c>.agent/mcp_config.json</c>，
    /// <c>mcpServers</c> 形态，可与已有服务器合并）。
    /// </summary>
    public static string AntigravityJson(string launcherToken) => McpServersJson(launcherToken);

    /// <summary>通用 MCP 客户端（Cursor / Cline 等 <c>mcpServers</c> 形态）。</summary>
    public static string GenericJson(string launcherToken) => McpServersJson(launcherToken);

    /// <summary>构造 <c>{"mcpServers":{"ayakaleaf":{"url":…,"headers":…}}}</c> 形态的配置。</summary>
    private static string McpServersJson(string token)
    {
        var servers = new JsonObject
        {
            ["ayakaleaf"] = new JsonObject
            {
                ["url"] = LauncherEndpoint,
                ["headers"] = new JsonObject { ["Authorization"] = "Bearer " + token },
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
