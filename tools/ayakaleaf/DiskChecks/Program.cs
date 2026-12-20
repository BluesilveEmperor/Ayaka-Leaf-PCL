using System.Formats.Tar;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Text.Json;
using PCL.Core.Ayakaleaf;
using static PCL.Core.Ayakaleaf.DiskMaintenanceService;

static void Check(bool ok, string title)
{
    if (!ok) throw new Exception("FAIL " + title);
    Console.WriteLine("PASS " + title);
}

static bool Rejects<T>(Action action) where T : Exception
{
    try { action(); return false; }
    catch (T) { return true; }
}

var temp = Directory.CreateTempSubdirectory("ayaka-check-");
try
{
    Check(FormatSize(null) == "—" && FormatSize(0) == "0 B" && FormatSize(1L << 30) == "1 GiB", "size labels");
    Check(new SessionDisk("storage", 5, 10).GapBytes == 0 && new SessionDisk("swap", 10, null).GapBytes == null,
        "unknown usage and metadata differences");
    Check(WarningFor(21L << 30, 12L << 30, 20) != null && WarningFor(0, 1L << 30, 20) != null &&
        WarningFor(10, 1, 0) == null && WarningFor(19L << 30, 5L << 30, 20) == null, "warning thresholds");
    var metrics = ParseMetrics("fs.storage=102400000000\r\ndata.history=42\neligible=0\ndone=0\n");
    Check(metrics["fs.storage"] == 102400000000 && metrics["eligible"] == 0 && !metrics.ContainsKey("done"), "WSLC result");
    Check(Rejects<IOException>(() => ParseMetrics("eligible=12\n")) &&
          Rejects<IOException>(() => ParseMetrics("done=1\n")), "partial/error responses rejected");
    using (BeginOperation())
        Check(Rejects<InvalidOperationException>(() => BeginOperation()), "concurrent maintenance rejected");
    Check(!Busy, "operation lock released");
    Check(OnlyOwnContainers("{\"Names\":\"overleaf\"}\n{\"Names\":\"mongo\"}\n") &&
        !OnlyOwnContainers("{\"Names\":\"other\"}") && !OnlyOwnContainers("[]") &&
        !OnlyOwnContainers("unknown"), "unrelated workloads and unknown state block stop-and-clean");
    using (WslcInterop.EnterOffline())
        Check(!(await WslcInterop.RunAsync("list -q")).IsSuccess, "no session polling while offline");

    string[] documents =
    [
        "", "# preserved\n", "credentialStore: wincred\n", "session:\n  cpuCount: 3\n",
        "session:\r\n  cpuCount: 3\r\n  storagePath: 'C:\\old' # preserved\r\n  memorySize: 2GB\r\n"
    ];
    foreach (var doc in documents)
    {
        var updated = WslcStorageMigration.WithStoragePath(doc, @"D:\测试 O'Brien");
        Check(updated.Contains(@"storagePath: 'D:\测试 O''Brien'") && !updated.Contains(@"C:\old") &&
            new[] { "# preserved", "cpuCount: 3", "memorySize: 2GB", "credentialStore: wincred" }
                .All(key => !doc.Contains(key) || updated.Contains(key)), "YAML update with comments and quoted path");
    }
    Check(Rejects<IOException>(() => WslcStorageMigration.WithStoragePath("session: bad\n", @"D:\data")),
        "invalid session layout rejected");

    var testSettings = Path.Combine(temp.FullName, "settings.yaml");
    byte[] original = "session:\n  memorySize: 1GB"u8.ToArray();
    byte[] replacement = "session:\n  memorySize: 2GB"u8.ToArray();
    WslcStorageMigration.ReplaceSettings(testSettings, null, original);
    WslcStorageMigration.ReplaceSettings(testSettings, original, replacement);
    Check(Rejects<IOException>(() => WslcStorageMigration.ReplaceSettings(testSettings, original, replacement)),
        "concurrent settings edit rejected");
    WslcStorageMigration.ReplaceSettings(testSettings, replacement, original);
    Check(File.ReadAllBytes(testSettings).SequenceEqual(original), "settings rollback");
    WslcStorageMigration.ReplaceSettings(testSettings, original, null);
    Check(!File.Exists(testSettings), "rollback to missing settings");

    var source = temp.CreateSubdirectory("source");
    var volumes = source.CreateSubdirectory("volumes");
    var target = Path.Combine(temp.FullName, "target");
    var sample = new byte[1024 * 1024 + 5];
    Random.Shared.NextBytes(sample);
    File.WriteAllBytes(Path.Combine(source.FullName, "storage.vhdx"), sample);
    File.WriteAllText(Path.Combine(volumes.FullName, "overleaf_data.vhdx"), "sample data");
    var files = Files(source.FullName).ToArray();
    await WslcStorageMigration.CopyVerifiedAsync(source.FullName, target, files, _ => { }, default);
    Check(files.All(f => File.ReadAllBytes(f.FullName)
        .SequenceEqual(File.ReadAllBytes(Path.Combine(target, Path.GetRelativePath(source.FullName, f.FullName))))),
        "verified copy keeps both disks and originals");
    try
    {
        await WslcStorageMigration.CopyVerifiedAsync(source.FullName, target, files, _ => { }, default);
        throw new Exception("overwrote existing copy");
    }
    catch (IOException) { Check(true, "copy refuses to overwrite files"); }

    var id = new string('a', 64);
    foreach (var compressed in new[] { false, true })
    {
        var tarPath = Path.Combine(temp.FullName, "test" + compressed + ".tar.gz");
        using (var output = File.Create(tarPath))
        using (var stream = compressed ? new GZipStream(output, CompressionLevel.Fastest) : (Stream)output)
        using (var tar = new TarWriter(stream))
        {
            tar.WriteEntry(new PaxTarEntry(TarEntryType.RegularFile, "manifest.json")
            {
                DataStream = new MemoryStream(Encoding.UTF8.GetBytes("[{\"Config\":\"blobs/sha256/" + id + "\"}]"))
            });
        }
        Check(RuntimeImagePackages.MatchesImage(tarPath, id) && !RuntimeImagePackages.MatchesImage(tarPath, "wrong"),
            "archive must match installed image, gzip=" + compressed);
    }

    // Optional, read-only checks against a running WSLC session. No startup, stop, TRIM, or cleanup.
    if (args.Contains("--live"))
    {
        var live = await ProbeSessionAsync(24, 30, default);
        Check(live.ContainsKey("fs.storage") && live.ContainsKey("fs.overleaf_data") && live.ContainsKey("eligible"),
            "embedded read-only scan through WSLC stdin");
        var current = await ResolveSessionAsync(default);
        Console.WriteLine($"WSLC {FormatSize(Files(current).Sum(f => f.Length))}, eligible {FormatSize(live["eligible"])}");
        Check(new DriveInfo(current).AvailableFreeSpace > 0, "storage drive lookup");
        if (args.Contains("--packages"))
        {
            var list = await WslcInterop.RunAsync("images --no-trunc --format json");
            Check(list.IsSuccess, "installed images");
            foreach (var line in list.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries))
            {
                using var json = JsonDocument.Parse(line);
                var root = json.RootElement;
                var tag = $"{root.GetProperty("Repository")}:{root.GetProperty("Tag")}";
                var name = RuntimeImagePackages.Tags.FirstOrDefault(kv => kv.Value == tag).Key;
                if (name == null) continue;
                var file = Path.Combine("runtime", "images", name);
                if (File.Exists(file)) Check(RuntimeImagePackages.MatchesImage(file, root.GetProperty("ID").GetString()![7..]), name);
            }
        }
    }
}
finally { temp.Delete(recursive: true); }
