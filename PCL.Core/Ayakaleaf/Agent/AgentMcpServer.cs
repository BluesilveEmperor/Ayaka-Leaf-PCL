using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.App;
using PCL.Core.IO.Net.Http;
using PCL.Core.Logging;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>
/// 启动器本机 MCP 服务（MCP Streamable HTTP，JSON 响应模式，无状态）。
/// <para>
/// 仅绑定 <see cref="IPAddress.Loopback"/>，要求 <c>Authorization: Bearer &lt;token&gt;</c>
/// （或 <c>?token=</c>）；提供 Ayakaleaf 服务管理工具、项目发现工具，
/// 以及项目文件列出 / 读取 / 写入与编译工具。
/// 项目内容读写与编译经由启动器本机 MCP 单连接完成（见 <see cref="OverleafProjectContentService"/>），
/// 不再依赖 Overleaf 自带 MCP 或个人访问令牌。
/// </para>
/// </summary>
public sealed class AgentMcpServer : HttpServer
{
    /// <summary>MCP 端点路径。</summary>
    public const string EndpointPath = "/mcp";

    private const string ServerName = "ayakaleaf";
    private const string ServerVersion = "1.0.0";
    private const string DefaultProtocolVersion = "2024-11-05";

    /// <summary>可回显给客户端的协议版本（按协商顺序）。</summary>
    private static readonly string[] SupportedProtocolVersions =
    {
        "2025-06-18", "2025-03-26", "2024-11-05",
    };

    private readonly string _token;

    /// <param name="port">监听端口（仅回环）。</param>
    /// <param name="token">访问令牌（Bearer）。</param>
    public AgentMcpServer(int port, string token) : base(new[] { IPAddress.Loopback }, ToPort(port))
    {
        _token = token ?? throw new ArgumentNullException(nameof(token));
    }

    private static ushort ToPort(int port)
    {
        if (port < 1 || port > 65535)
            throw new ArgumentOutOfRangeException(nameof(port), "MCP 端口必须在 1–65535 之间。");
        return (ushort)port;
    }

    /// <summary>注册路由。</summary>
    protected override void Init()
    {
        Register(HttpMethod.Post, EndpointPath, HandlePostAsync);
        Register(HttpMethod.Post, EndpointPath + "/", HandlePostAsync);
        Register(HttpMethod.Post, "/", HandlePostAsync);
        Register(HttpMethod.Get, EndpointPath, _ => Task.FromResult(MethodNotAllowed()));
        Register(HttpMethod.Get, EndpointPath + "/", _ => Task.FromResult(MethodNotAllowed()));
        Register(HttpMethod.Get, "/health", _ => Task.FromResult(Health()));
    }

    // ---------------- HTTP 入口 ----------------

    private async Task<HttpRouteResponse> HandlePostAsync(HttpListenerRequest request)
    {
        if (!IsLoopback(request))
            return Plain("Only local requests are allowed.", HttpStatusCode.Forbidden);
        if (!IsAuthorized(request))
            return Plain("Unauthorized", HttpStatusCode.Unauthorized);

        string body;
        try
        {
            using var reader = new StreamReader(request.InputStream, Encoding.UTF8);
            body = await reader.ReadToEndAsync().ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            return JsonRpcError(null, -32700, "Parse error: " + ex.Message);
        }

        JsonNode? node;
        try
        {
            node = JsonNode.Parse(body);
        }
        catch (JsonException)
        {
            return JsonRpcError(null, -32700, "Parse error");
        }
        if (node is null)
            return JsonRpcError(null, -32700, "Parse error");

        try
        {
            // 批量请求：逐个处理，通知不计入响应
            if (node is JsonArray batch)
            {
                var results = new JsonArray();
                foreach (var item in batch)
                {
                    if (item is not JsonObject single) continue;
                    var result = await ProcessAsync(single, CancellationToken.None).ConfigureAwait(false);
                    if (result is not null) results.Add(result);
                }
                return results.Count == 0 ? Accepted() : JsonResponse(results);
            }

            if (node is JsonObject requestObj)
            {
                var result = await ProcessAsync(requestObj, CancellationToken.None).ConfigureAwait(false);
                return result is null ? Accepted() : JsonResponse(result);
            }

            return JsonRpcError(null, -32600, "Invalid Request");
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "[Ayakaleaf] MCP 请求处理异常");
            return JsonRpcError(null, -32603, "Internal error");
        }
    }

    // ---------------- JSON-RPC ----------------

    private static async Task<JsonObject?> ProcessAsync(JsonObject request, CancellationToken ct)
    {
        var id = request["id"]?.DeepClone();
        var method = request["method"]?.GetValue<string>();
        if (string.IsNullOrEmpty(method))
            return BuildError(id, -32600, "Invalid Request");

        // 通知类消息（如 notifications/initialized）：返回 202，无响应体
        if (method.StartsWith("notifications/", StringComparison.Ordinal))
            return null;

        switch (method)
        {
            case "initialize":
                return BuildResult(id, BuildInitialize(request["params"] as JsonObject));
            case "ping":
                return BuildResult(id, new JsonObject());
            case "tools/list":
                return BuildResult(id, BuildToolsList());
            case "tools/call":
                return await CallToolAsync(id, request["params"] as JsonObject, ct).ConfigureAwait(false);
            default:
                return BuildError(id, -32601, "Method not found: " + method);
        }
    }

    private static JsonObject BuildInitialize(JsonObject? parameters)
    {
        var requested = parameters?["protocolVersion"]?.GetValue<string>();
        var version = DefaultProtocolVersion;
        foreach (var supported in SupportedProtocolVersions)
        {
            if (string.Equals(supported, requested, StringComparison.Ordinal))
            {
                version = supported;
                break;
            }
        }

        return new JsonObject
        {
            ["protocolVersion"] = version,
            ["capabilities"] = new JsonObject
            {
                ["tools"] = new JsonObject { ["listChanged"] = false },
            },
            ["serverInfo"] = new JsonObject
            {
                ["name"] = ServerName,
                ["version"] = ServerVersion,
            },
            ["instructions"] =
                "本服务管理本机 Ayakaleaf（Overleaf）服务栈，并让 Agent 仅经这一个连接即可在工作台内" +
                "直接列出 / 读取 / 写入项目文件并触发编译（无需 git 或本地克隆）。\n" +
                "① 首先调用 overleaf_context：一次获得服务状态、默认项目、文件树概要与快速上手说明。\n" +
                "② 项目工具的 project_id 可省略，缺省作用于设置页选中的默认项目；未设置默认项目时，" +
                "请在设置页选择默认项目或在调用时显式传入 project_id。\n" +
                "③ 编辑闭环：overleaf_read_file → overleaf_edit_file（局部修改，推荐）/ overleaf_write_file（整文件重写 / 新建）" +
                "→ overleaf_compile（编译返回日志尾部，可选返回 PDF 本机路径）。\n" +
                "④ 图片 / PDF 等二进制文件用 overleaf_upload_file 从本机绝对路径上传" +
                "（父目录自动创建；重名会被拒绝，覆盖需先在工作台删除原文件）。\n" +
                "⑤ 写入与编辑器保存同通道，工作台与在线协作者实时可见；overleaf_write_file 为整文件替换『最后写入者胜』，" +
                "overleaf_edit_file 为精准局部修改（全或无、写后读回校验）。\n" +
                "⑥ 服务未运行时先调用 ayakaleaf_start，待状态变为运行中后重试；本服务不提供文件删除工具" +
                "（删除 / 重命名请在 Overleaf 工作台操作）。",
        };
    }

    private static JsonObject BuildToolsList()
    {
        var tools = new JsonArray();
        foreach (var tool in AgentMcpTools.All)
        {
            tools.Add(new JsonObject
            {
                ["name"] = tool.Name,
                ["description"] = tool.Description,
                ["inputSchema"] = tool.InputSchema.DeepClone(),
            });
        }
        return new JsonObject { ["tools"] = tools };
    }

    private static async Task<JsonObject> CallToolAsync(JsonNode? id, JsonObject? parameters, CancellationToken ct)
    {
        var name = parameters?["name"]?.GetValue<string>();
        if (string.IsNullOrEmpty(name))
            return BuildError(id, -32602, "Invalid params: tool name is required");

        var arguments = parameters?["arguments"] as JsonObject;
        var tool = AgentMcpTools.Find(name);
        if (tool is null)
            return BuildError(id, -32602, "Unknown tool: " + name);

        McpToolResult result;
        try
        {
            result = await tool.Handler(arguments, ct).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, $"[Ayakaleaf] MCP 工具 {name} 执行失败");
            result = McpToolResult.Fail($"工具执行失败：{ex.Message}");
        }

        var content = new JsonArray
        {
            new JsonObject { ["type"] = "text", ["text"] = result.Text },
        };
        var payload = new JsonObject { ["content"] = content };
        if (result.IsError) payload["isError"] = true;
        return BuildResult(id, payload);
    }

    private static JsonObject BuildResult(JsonNode? id, JsonNode result) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id?.DeepClone(),
        ["result"] = result,
    };

    private static JsonObject BuildError(JsonNode? id, int code, string message) => new()
    {
        ["jsonrpc"] = "2.0",
        ["id"] = id?.DeepClone(),
        ["error"] = new JsonObject { ["code"] = code, ["message"] = message },
    };

    // ---------------- 鉴权与响应 ----------------

    private static bool IsLoopback(HttpListenerRequest request)
    {
        var remote = request.RemoteEndPoint?.Address;
        if (remote is null) return true;
        return IPAddress.IsLoopback(remote);
    }

    private bool IsAuthorized(HttpListenerRequest request)
    {
        var provided = ReadToken(request);
        if (string.IsNullOrEmpty(provided)) return false;
        var a = Encoding.UTF8.GetBytes(provided);
        var b = Encoding.UTF8.GetBytes(_token);
        return a.Length == b.Length && CryptographicOperations.FixedTimeEquals(a, b);
    }

    private static string? ReadToken(HttpListenerRequest request)
    {
        var header = request.Headers["Authorization"];
        if (!string.IsNullOrEmpty(header) &&
            header.StartsWith("Bearer ", StringComparison.OrdinalIgnoreCase))
            return header["Bearer ".Length..].Trim();
        return request.QueryString["token"];
    }

    private static HttpRouteResponse JsonRpcError(JsonNode? id, int code, string message) =>
        JsonResponse(BuildError(id, code, message));

    private static HttpRouteResponse JsonResponse(JsonNode payload)
    {
        var bytes = Encoding.UTF8.GetBytes(payload.ToJsonString());
        return new HttpRouteResponse
        {
            StatusCode = HttpStatusCode.OK,
            ContentType = "application/json; charset=utf-8",
            ContentEncoding = Encoding.UTF8,
            ContentLength = bytes.Length,
            InputStream = new MemoryStream(bytes, writable: false),
        };
    }

    private static HttpRouteResponse Plain(string text, HttpStatusCode status)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        return new HttpRouteResponse
        {
            StatusCode = status,
            ContentType = "text/plain; charset=utf-8",
            ContentEncoding = Encoding.UTF8,
            ContentLength = bytes.Length,
            InputStream = new MemoryStream(bytes, writable: false),
        };
    }

    private static HttpRouteResponse Accepted() => new()
    {
        StatusCode = (HttpStatusCode)202,
        ContentLength = 0,
    };

    private static HttpRouteResponse MethodNotAllowed() => Plain("Method Not Allowed", HttpStatusCode.MethodNotAllowed);

    private static HttpRouteResponse Health()
    {
        var payload = new JsonObject
        {
            ["ok"] = true,
            ["name"] = ServerName,
            ["version"] = ServerVersion,
        };
        return JsonResponse(payload);
    }
}

/// <summary>
/// 本机 MCP 服务宿主：按配置启停、生成并持久化访问令牌。
/// 设置页开关/端口变化调用 <see cref="ApplyConfig"/> 即时生效（无需重启启动器）。
/// </summary>
public static class AgentMcpHost
{
    private static readonly object Sync = new();
    private static AgentMcpServer? _server;

    /// <summary>服务是否正在监听。</summary>
    public static bool IsRunning
    {
        get { lock (Sync) return _server != null; }
    }

    /// <summary>最近一次启动失败的说明（成功时为 null）。</summary>
    public static string? LastError { get; private set; }

    /// <summary>当前监听端口（未运行时为配置端口）。</summary>
    public static int EffectivePort
    {
        get { lock (Sync) return _server?.Port ?? Config.Ayakaleaf.McpPort; }
    }

    /// <summary>MCP 端点地址（供界面与配置片段展示）。</summary>
    public static string EndpointUrl => $"http://127.0.0.1:{Config.Ayakaleaf.McpPort}{AgentMcpServer.EndpointPath}";

    /// <summary>
    /// 取访问令牌；为空时生成 32 字节随机值（base64url）并持久化。
    /// </summary>
    public static string EnsureToken()
    {
        var token = (Config.Ayakaleaf.McpToken ?? "").Trim();
        if (token.Length >= 24) return token;
        token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32))
            .Replace('+', '-').Replace('/', '_').TrimEnd('=');
        Config.Ayakaleaf.McpToken = token;
        return token;
    }

    /// <summary>重置访问令牌（设置页按钮）；服务运行时立即按新令牌重启。</summary>
    public static string ResetToken()
    {
        Config.Ayakaleaf.McpToken = "";
        var token = EnsureToken();
        ApplyConfig();
        return token;
    }

    /// <summary>启动器启动时调用：配置开启则尝试启动，失败只记日志。</summary>
    public static void StartIfEnabled()
    {
        if (!Config.Ayakaleaf.McpEnabled) return;
        ApplyConfig();
    }

    /// <summary>按当前配置重启服务（关闭即停止）。</summary>
    public static void ApplyConfig()
    {
        Stop();
        if (!Config.Ayakaleaf.McpEnabled) return;
        try
        {
            var port = Config.Ayakaleaf.McpPort;
            var token = EnsureToken();
            var server = new AgentMcpServer(port, token);
            server.Start();
            lock (Sync) _server = server;
            LastError = null;
            LogWrapper.Info($"[Ayakaleaf] 本机 MCP 服务已启动：http://127.0.0.1:{port}{AgentMcpServer.EndpointPath}");
        }
        catch (Exception ex)
        {
            LastError = ex is HttpListenerException
                ? $"端口 {Config.Ayakaleaf.McpPort} 无法监听（可能已被占用）：{ex.Message}"
                : ex.Message;
            LogWrapper.Warn(ex, "[Ayakaleaf] 启动本机 MCP 服务失败");
        }
    }

    /// <summary>停止服务（启动器退出或关闭开关时调用）。</summary>
    public static void Stop()
    {
        AgentMcpServer? server;
        lock (Sync)
        {
            server = _server;
            _server = null;
        }
        try
        {
            server?.Dispose();
        }
        catch (Exception ex)
        {
            LogWrapper.Warn(ex, "[Ayakaleaf] 停止本机 MCP 服务失败");
        }
    }
}
