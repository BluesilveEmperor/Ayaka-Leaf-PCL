using System;
using System.Collections.Generic;
using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.VisualBasic.FileIO;

namespace PCL.Core.Ayakaleaf;

/// <summary>只处理内置名称且能与本机完整镜像 ID 对应的单镜像离线包。</summary>
public static class RuntimeImagePackages
{
    public sealed record InstalledPackage(string Path, string Tag, string Id, long Bytes, DateTime ModifiedUtc);

    internal static readonly IReadOnlyDictionary<string, string> Tags =
        AyakaleafService.OverleafVariants.ToDictionary(v => v.TarballName, v => v.Tag, StringComparer.OrdinalIgnoreCase)
            .Concat(new Dictionary<string, string>
            {
                ["mongo-8.0.tar.gz"] = AyakaleafService.MongoImage,
                ["redis-7.tar.gz"] = AyakaleafService.RedisImage,
                ["git-bridge.tar.gz"] = AyakaleafService.GitBridgeImage
            }).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

    private static string Folder
    {
        get
        {
            var runtime = new DirectoryInfo(AyakaleafService.RuntimeDirectory);
            var root = runtime.ResolveLinkTarget(true)?.FullName ?? runtime.FullName;
            var images = new DirectoryInfo(Path.Combine(root, "images"));
            if (!images.Exists || images.Attributes.HasFlag(FileAttributes.ReparsePoint))
                throw new IOException("未找到独立的镜像包目录。");
            return images.FullName;
        }
    }

    private static async Task<Dictionary<string, string>> InstalledAsync(CancellationToken ct)
    {
        var result = await WslcInterop.RunAsync("images --no-trunc --format json", 30000, ct).ConfigureAwait(false);
        if (!result.IsSuccess) throw new IOException("无法核对 WSLC 本地镜像。");
        var installed = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in result.Stdout.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            using var doc = JsonDocument.Parse(line);
            var item = doc.RootElement;
            var id = item.GetProperty("ID").GetString();
            if (id is { Length: 71 } && id.StartsWith("sha256:", StringComparison.Ordinal))
                installed[$"{item.GetProperty("Repository")}:{item.GetProperty("Tag")}"] = id[7..];
        }
        return installed;
    }

    internal static bool MatchesImage(string path, string id)
    {
        using var file = File.OpenRead(path);
        var gzip = file.ReadByte() == 0x1f && file.ReadByte() == 0x8b;
        file.Position = 0;
        using var input = gzip ? new GZipStream(file, CompressionMode.Decompress) : (Stream)file;
        using var reader = new TarReader(input);
        while (reader.GetNextEntry() is { } entry)
        {
            if (entry.Name is not ("manifest.json" or "./manifest.json")) continue;
            if (entry.Length > 1_048_576 || entry.DataStream == null) return false;
            using var json = JsonDocument.Parse(entry.DataStream);
            var manifest = json.RootElement;
            if (manifest.ValueKind != JsonValueKind.Array || manifest.GetArrayLength() != 1 ||
                !manifest[0].TryGetProperty("Config", out var config)) return false;
            var name = config.GetString();
            return name == $"blobs/sha256/{id}" || name == $"{id}.json";
        }
        return false;
    }

    public static async Task<List<InstalledPackage>> FindInstalledAsync(Action<string> progress, CancellationToken ct = default)
    {
        var installed = await InstalledAsync(ct).ConfigureAwait(false);
        var folder = Folder;
        var packages = new List<InstalledPackage>();
        foreach (var (name, tag) in Tags)
        {
            var file = new FileInfo(Path.Combine(folder, name));
            if (!file.Exists || file.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                !installed.TryGetValue(tag, out var id)) continue;
            progress("核对镜像 ID，可能需要数分钟。" + name);
            var package = new InstalledPackage(file.FullName, tag, id, file.Length, file.LastWriteTimeUtc);
            if (await Task.Run(() => MatchesImage(package.Path, id), ct).ConfigureAwait(false))
                packages.Add(package);
        }
        return packages;
    }

    public static async Task RecycleAsync(IReadOnlyList<InstalledPackage> packages)
    {
        using var operation = DiskMaintenanceService.BeginOperation();
        var installed = await InstalledAsync(CancellationToken.None);
        var folder = Folder;
        foreach (var package in packages)
        {
            var file = new FileInfo(package.Path);
            if (!string.Equals(folder, file.DirectoryName, StringComparison.OrdinalIgnoreCase) ||
                !Tags.TryGetValue(file.Name, out var tag) || tag != package.Tag ||
                !installed.TryGetValue(tag, out var current) || current != package.Id ||
                !file.Exists || file.Attributes.HasFlag(FileAttributes.ReparsePoint) ||
                file.Length != package.Bytes || file.LastWriteTimeUtc != package.ModifiedUtc)
                throw new IOException("镜像或离线包已发生变化，已中止。请重新核对。");
            FileSystem.DeleteFile(file.FullName, UIOption.AllDialogs, RecycleOption.SendToRecycleBin,
                UICancelOption.ThrowException);
        }
    }
}
