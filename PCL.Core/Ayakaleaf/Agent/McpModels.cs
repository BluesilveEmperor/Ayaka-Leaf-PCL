using System;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>MCP <c>tools/call</c> 执行结果（文本内容 + 是否错误）。</summary>
/// <param name="Text">返回给 agent 的文本（通常为 JSON 或说明）。</param>
/// <param name="IsError">true 表示工具执行失败（MCP <c>isError</c>）。</param>
public sealed record McpToolResult(string Text, bool IsError = false)
{
    /// <summary>成功结果。</summary>
    public static McpToolResult Ok(string text) => new(text);

    /// <summary>失败结果。</summary>
    public static McpToolResult Fail(string text) => new(text, true);
}

/// <summary>MCP 工具定义。</summary>
/// <param name="Name">工具名（snake_case）。</param>
/// <param name="Description">工具说明（供模型选择，写清副作用与前置条件）。</param>
/// <param name="InputSchema">JSON Schema（object）。</param>
/// <param name="Handler">执行体；参数为 <c>tools/call</c> 的 arguments（可能为 null）。</param>
internal sealed record McpToolDefinition(
    string Name,
    string Description,
    JsonObject InputSchema,
    Func<JsonObject?, CancellationToken, Task<McpToolResult>> Handler);
