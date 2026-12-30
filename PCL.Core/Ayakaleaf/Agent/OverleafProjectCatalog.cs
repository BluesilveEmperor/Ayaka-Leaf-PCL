using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Users;

namespace PCL.Core.Ayakaleaf.Agent;

/// <summary>Overleaf 项目摘要（MCP 接入配置与「项目发现」工具用）。</summary>
/// <param name="Id">项目标识（24 位十六进制 ObjectId）。</param>
/// <param name="Name">项目名。</param>
/// <param name="LastUpdated">最近更新时间（ISO 8601，可能为空）。</param>
public sealed record OverleafProjectInfo(string Id, string Name, string? LastUpdated);

/// <summary>
/// 当前本地用户可访问的 Overleaf 项目目录。
/// 只读查询 mongo（<c>projects</c> 集合按 owner / collaborator 过滤），
/// 与工作台、FolderSync 使用同一账号体系；项目树/内容操作仍走 Overleaf MCP 或编辑器通道。
/// </summary>
public static class OverleafProjectCatalog
{
    /// <summary>mongosh 输出行前缀（避开 mongosh 可能的启动提示）。</summary>
    private const string OutputMarker = "AYAKA_PROJECTS:";

    /// <summary>
    /// 列出当前本地用户的 Overleaf 项目（按最近更新倒序，最多 200 个）。
    /// 服务未运行时抛出 <see cref="InvalidOperationException"/>（消息可直接展示）。
    /// </summary>
    public static Task<List<OverleafProjectInfo>> ListAsync(CancellationToken ct = default) =>
        QueryAsync(null, ct);

    // 按 ID 校验归属必须先过滤再分页，否则最近 200 项以外的项目会被误判为无权访问。
    internal static async Task<List<OverleafProjectInfo>> QueryAsync(string? projectId, CancellationToken ct)
    {
        if (projectId != null && (projectId.Length != 24 || !projectId.All(char.IsAsciiHexDigit)))
            throw new InvalidOperationException("project_id 必须是 24 位十六进制项目标识。");
        var userName = LocalUserSession.Instance.Current?.UserName;
        if (!await AyakaleafService.IsContainerRunningAsync(AyakaleafService.OverleafContainer).ConfigureAwait(false))
            throw new InvalidOperationException("Ayakaleaf 服务未在运行，请先启动服务后再读取项目列表。");

        string email;
        try
        {
            if (string.IsNullOrWhiteSpace(userName))
                throw new InvalidOperationException("当前未登录启动器本地用户。");
            var account = await AyakaleafAccountService.GetOrCreateAccountAsync(userName).ConfigureAwait(false);
            email = account.Email;
        }
        catch (InvalidOperationException)
        {
            throw;
        }
        catch (Exception ex)
        {
            throw new InvalidOperationException("读取 Overleaf 账号失败：" + ex.Message);
        }

        // 单行 JS、内层只用单引号（wslc 命令行约定，与 FolderSyncService 同款）
        var safeEmail = email.Replace("\\", "\\\\").Replace("'", "\\'");
        var filter = projectId == null ? "" : "_id:ObjectId('" + projectId + "'),";
        var js =
            "var u=db.getSiblingDB('sharelatex').users.findOne({email:'" + safeEmail + "'},{_id:1});" +
            "if(!u){print('" + OutputMarker + "[]')}else{" +
            "print('" + OutputMarker + "'+JSON.stringify(db.getSiblingDB('sharelatex').projects.find(" +
            "{" + filter + "$or:[{owner_ref:u._id},{collaberator_refs:u._id}]},{name:1,lastUpdated:1})" +
            ".sort({lastUpdated:-1}).limit(200).toArray().map(function(p){" +
            "return {id:p._id.toString(),name:p.name,lastUpdated:p.lastUpdated?p.lastUpdated.toISOString():null}})))" +
            "}";

        var result = await WslcInterop.RunAsync(
            $"exec {AyakaleafService.MongoContainer} mongosh --quiet --eval \"{js}\"", 60000, ct)
            .ConfigureAwait(false);
        if (!result.IsSuccess)
            throw new InvalidOperationException("查询项目列表失败：" + result.ErrorText.Trim());

        if (LocalUserSession.Instance.Current?.UserName != userName)
            throw new InvalidOperationException("本地用户已切换，请重新查询项目。");
        foreach (var rawLine in result.Stdout.Replace("\r\n", "\n").Split('\n'))
        {
            var line = rawLine.Trim();
            if (!line.StartsWith(OutputMarker, StringComparison.Ordinal)) continue;
            var json = line[OutputMarker.Length..];
            return ParseProjects(json);
        }
        throw new InvalidOperationException("查询项目列表失败：mongo 未返回预期结果。");
    }

    private static List<OverleafProjectInfo> ParseProjects(string json)
    {
        var list = new List<OverleafProjectInfo>();
        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
            foreach (var item in doc.RootElement.EnumerateArray())
            {
                var id = item.TryGetProperty("id", out var idNode) ? idNode.GetString() : null;
                var name = item.TryGetProperty("name", out var nameNode) ? nameNode.GetString() : null;
                var updated = item.TryGetProperty("lastUpdated", out var updatedNode) &&
                              updatedNode.ValueKind == JsonValueKind.String
                    ? updatedNode.GetString()
                    : null;
                if (string.IsNullOrEmpty(id)) continue;
                list.Add(new OverleafProjectInfo(id, name ?? "(未命名项目)", updated));
            }
        }
        catch (JsonException)
        {
            // 返回空列表：调用方按「无项目」展示
            list.Clear();
        }
        return list;
    }
}
