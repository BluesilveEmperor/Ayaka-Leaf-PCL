using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using YamlDotNet.RepresentationModel;

namespace PCL.Core.Ayakaleaf;

/// <summary>
/// WSLC 修改 session.storagePath 不会搬运已有数据。只切换到经校验的副本，保留原始会话。
/// </summary>
public static class WslcStorageMigration
{
    private static readonly StringComparer Paths = StringComparer.OrdinalIgnoreCase;

    public static async Task<string> MigrateAsync(string expectedDirectory, string targetRoot,
        Action<string> progress, CancellationToken ct = default)
    {
        using var operation = DiskMaintenanceService.BeginOperation();
        await DiskMaintenanceService.RequireIdleAsync(ct).ConfigureAwait(false);
        var source = new DirectoryInfo(await DiskMaintenanceService.ResolveSessionAsync(ct).ConfigureAwait(false));
        if (!Paths.Equals(source.FullName, expectedDirectory) || !Paths.Equals(source.Parent?.Name, "sessions")
            || !Paths.Equals(source.Parent?.Parent?.Name, "wslc"))
            throw new IOException("当前会话目录已变化或布局不受支持，请重新分析。");
        var target = new DirectoryInfo(targetRoot);
        if (!target.Exists || Paths.Equals(target.Root.FullName, source.Root.FullName))
            throw new IOException("请在另一块本地磁盘上选择现有文件夹。");
        var drive = new DriveInfo(target.Root.FullName);
        if (drive.DriveType != DriveType.Fixed || drive.DriveFormat != "NTFS")
            throw new IOException("请选择本地固定磁盘上的 NTFS 目录。");
        var destination = Path.Combine(target.FullName, "wslc", "sessions", source.Name);
        if (Directory.Exists(destination) || File.Exists(destination))
            throw new IOException("目标已有同名会话，不会覆盖。请选择其他文件夹。");
        CheckParents(new DirectoryInfo(Path.GetDirectoryName(destination)!));
        CheckParents(new DirectoryInfo(Path.Combine(source.FullName, "volumes")));
        var settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "wslc", "settings.yaml");
        if (File.Exists(settings) && File.GetAttributes(settings).HasFlag(FileAttributes.ReparsePoint))
            throw new IOException("WSLC 设置文件是链接，已取消迁移。");
        var original = File.Exists(settings) ? File.ReadAllBytes(settings) : null;
        var text = original == null ? "" : new UTF8Encoding(false, true).GetString(original).TrimStart('\uFEFF');
        var updated = Encoding.UTF8.GetBytes(WithStoragePath(text, target.FullName));
        var files = SourceFiles(source);
        if (drive.AvailableFreeSpace < files.Sum(f => f.Length) + (1L << 30))
            throw new IOException("目标盘空间不足，复制完成后至少需要保留 1 GiB 可用空间。");

        progress("正在释放 WSLC 会话…");
        using var offline = WslcInterop.EnterOffline();
        var inventory = await InventoryAsync(ct).ConfigureAwait(false);
        await VhdxCompactionService.ReleaseSessionAsync(files.Select(f => f.FullName).ToArray(), ct)
            .ConfigureAwait(false);
        var stage = destination + ".copy-" + Guid.NewGuid().ToString("N");
        try
        {
            await CopyVerifiedAsync(source.FullName, stage, files, progress, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            Directory.Move(stage, destination);
        }
        catch (Exception ex)
        {
            throw new IOException($"复制未完成，未切换存储路径。暂存目录 {stage}。{ex.Message}", ex);
        }

        progress("正在切换并核对容器、镜像和数据卷…");
        // 切换后必须完成校验或回滚，不响应中途取消。
        try { ReplaceSettings(settings, original, updated); }
        catch (Exception ex)
        {
            throw new IOException($"无法切换存储路径，原会话未移动。已校验的副本位于 {destination}。{ex.Message}", ex);
        }
        try
        {
            var expected = Path.Combine(destination, "volumes", "overleaf_data.vhdx");
            var info = await WslcInterop.RunOfflineAsync("volume inspect overleaf_data", 60000, CancellationToken.None)
                .ConfigureAwait(false);
            if (!info.IsSuccess) throw new IOException("目标会话未识别 Overleaf 数据卷。");
            using var doc = JsonDocument.Parse(info.Stdout);
            var path = doc.RootElement[0].GetProperty("Status").GetProperty("HostPath").GetString();
            var targetInventory = await InventoryAsync(CancellationToken.None).ConfigureAwait(false);
            if (!Paths.Equals(path, expected) || !inventory.SequenceEqual(targetInventory))
                throw new IOException("迁移后会话路径、容器或镜像清单不匹配。");
        }
        catch (Exception ex)
        {
            try
            {
                var list = await WslcInterop.RunOfflineAsync("list -q", 15000, CancellationToken.None).ConfigureAwait(false);
                var released = false;
                if (list.IsSuccess && string.IsNullOrWhiteSpace(list.Stdout))
                    released = (await WslcInterop.RunOfflineAsync("system session terminate", 60000, CancellationToken.None)
                        .ConfigureAwait(false)).IsSuccess;
                ReplaceSettings(settings, updated, original);
                if (!released)
                    throw new IOException("原配置已写回，但无法确认新会话已释放。请关闭其他 WSLC 工具并检查当前会话。");
            }
            catch (Exception rollback)
            {
                throw new IOException($"请勿启动服务。恢复 {settings} 失败，请核对原目录 {source.FullName}。{rollback.Message}", ex);
            }
            throw new IOException($"校验失败，已恢复原设置。请核对会话后再启动。副本保留在 {destination}。{ex.Message}", ex);
        }
        return $"已切换至 {destination}。原目录 {source.FullName} 仍保留，请验证项目及备份后再处理旧副本。";
    }

    private static void CheckParents(DirectoryInfo? dir)
    {
        for (; dir != null; dir = dir.Parent)
            if (dir.Exists && dir.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("迁移路径不能包含目录联接或符号链接。");
    }

    private static FileInfo[] SourceFiles(DirectoryInfo source)
    {
        var entries = source.EnumerateFileSystemInfos().Where(f => f.Name != "volumes")
            .Concat(new DirectoryInfo(Path.Combine(source.FullName, "volumes")).EnumerateFileSystemInfos())
            .ToArray();
        if (entries.Any(e => e is not FileInfo || !Paths.Equals(e.Extension, ".vhdx")
                            || e.Attributes.HasFlag(FileAttributes.ReparsePoint)))
            throw new IOException("会话中含额外目录、链接或未知文件，无法安全迁移。");
        // 交换盘在下一次会话启动时自动重建。
        return entries.Cast<FileInfo>().Where(f => !Paths.Equals(f.FullName, Path.Combine(source.FullName, "swap.vhdx"))).ToArray();
    }

    private static async Task<string[]> InventoryAsync(CancellationToken ct)
    {
        var ids = new List<string>();
        foreach (var command in new[] { "images -aq --no-trunc", "list -aq --no-trunc", "volume list -q" })
        {
            var result = await WslcInterop.RunOfflineAsync(command, 30000, ct).ConfigureAwait(false);
            if (!result.IsSuccess) throw new IOException("无法读取 WSLC 迁移清单。");
            ids.AddRange(result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(id => command + " " + id));
        }
        return ids.Order(StringComparer.Ordinal).ToArray();
    }

    internal static async Task CopyVerifiedAsync(string source, string stage, FileInfo[] files,
        Action<string> progress, CancellationToken ct)
    {
        var locks = new List<FileStream>();
        try
        {
            // 整组持有独占句柄，避免复制期间其他 WSLC 客户端写入。
            foreach (var f in files)
                locks.Add(File.Open(f.FullName, FileMode.Open, FileAccess.Read, FileShare.None));
            Directory.CreateDirectory(Path.Combine(stage, "volumes"));
            var buffer = new byte[1024 * 1024];
            for (var i = 0; i < files.Length; i++)
            {
                var input = locks[i];
                var name = Path.GetRelativePath(source, input.Name);
                progress($"正在复制 {i + 1}/{files.Length}  {name}…");
                await using var copy = new FileStream(Path.Combine(stage, name), FileMode.CreateNew,
                    FileAccess.ReadWrite, FileShare.None, buffer.Length, FileOptions.Asynchronous);
                using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                int n;
                while ((n = await input.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
                {
                    hash.AppendData(buffer, 0, n);
                    await copy.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                }
                progress($"正在校验 {i + 1}/{files.Length}  {name}…");
                copy.Flush(true);
                copy.Position = 0;
                var actual = await SHA256.HashDataAsync(copy, ct).ConfigureAwait(false);
                if (input.Length != copy.Length || !actual.SequenceEqual(hash.GetHashAndReset()))
                    throw new IOException($"{name} 的 SHA256 校验失败。");
            }
        }
        finally { foreach (var handle in locks) handle.Dispose(); }
    }

    // 只替换目标标量或插入一个键，保留用户原有的注释、缩进和其他配置。
    internal static string WithStoragePath(string yaml, string root)
    {
        var stream = new YamlStream();
        stream.Load(new StringReader(yaml));
        var path = "'" + root.Replace("'", "''") + "'";
        var line = "storagePath: " + path;
        string result;
        if (stream.Documents.Count == 0)
            result = yaml + "\nsession:\n  " + line + "\n";
        else if (stream.Documents.Count != 1 || stream.Documents[0].RootNode is not YamlMappingNode map)
            throw new IOException("不支持当前 WSLC 设置格式。");
        else if (!map.Children.TryGetValue("session", out var session))
            result = yaml + "\nsession:\n  " + line + "\n";
        else if (session is not YamlMappingNode values)
            throw new IOException("WSLC session 配置格式不正确。");
        else if (values.Children.TryGetValue("storagePath", out var old) && old is YamlScalarNode)
            result = yaml[..(int)old.Start.Index] + path + yaml[(int)old.End.Index..];
        else if (values.Children.Keys.FirstOrDefault() is { } first)
            result = yaml.Insert((int)first.Start.Index, line + "\n" + new string(' ', (int)first.Start.Column - 1));
        else throw new IOException("WSLC 配置格式不支持自动切换。");
        var check = new YamlStream();
        check.Load(new StringReader(result));
        if (check.Documents.Count != 1 || check.Documents[0].RootNode["session"]["storagePath"] is not YamlScalarNode value
            || value.Value != root) throw new IOException("无法验证新的 WSLC 存储配置。");
        return result;
    }

    internal static void ReplaceSettings(string path, byte[]? expected, byte[]? replacement)
    {
        if (File.Exists(path) != (expected != null) || expected != null && !File.ReadAllBytes(path).SequenceEqual(expected))
            throw new IOException($"配置已被其他程序修改，未覆盖 {path}。");
        var id = Guid.NewGuid().ToString("N");
        if (replacement == null)
        {
            File.Move(path, path + "." + id + ".bak");
            return;
        }
        var tmp = path + "." + id + ".tmp";
        File.WriteAllBytes(tmp, replacement);
        if (expected == null) File.Move(tmp, path);
        else File.Replace(tmp, path, path + "." + id + ".bak");
    }
}
