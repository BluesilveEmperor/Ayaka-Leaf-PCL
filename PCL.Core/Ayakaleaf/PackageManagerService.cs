using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace PCL.Core.Ayakaleaf;

public sealed record TexPackageInfo(string Name, string ShortDesc, bool Installed, string Category)
{
    public bool IsCollection => Category is "Collection" or "Scheme";
    public string? RequiredBy { get; internal set; }
    public IReadOnlyList<string> Files { get; init; } = Array.Empty<string>();
    public string? Protection => IsCollection ? "集合或安装方案" :
        Category is not ("Package" or "ConTeXt") ? "TeX Live 核心组件" :
        RequiredBy != null ? $"被 {RequiredBy} 依赖" : null;
}

public sealed record PackageOperationResult(bool Success, string Output)
{
    public static PackageOperationResult Ok(string output) => new(true, output);
    public static PackageOperationResult Fail(string output) => new(false, output);
}

/// <summary>仅管理服务容器内的 TeX Live。安装状态和反向依赖始终来自本地包库。</summary>
public static class PackageManagerService
{
    private const string Container = AyakaleafService.OverleafContainer;
    private const int InstallTimeoutMs = 30 * 60_000;
    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;
    private static readonly string Manifest = Path.Combine(AppContext.BaseDirectory, "data", "ayakaleaf", "tex-packages.txt");
    private static readonly Regex PackageName = new(@"\A[A-Za-z0-9][A-Za-z0-9_+-]*\z", RegexOptions.CultureInvariant);
    private static bool IsPackageName(string name) => PackageName.IsMatch(name) &&
        !name.StartsWith("collection-", StringComparison.OrdinalIgnoreCase) &&
        !name.StartsWith("scheme-", StringComparison.OrdinalIgnoreCase);

    public static async Task<bool> IsAvailableAsync(CancellationToken ct = default)
    {
        var r = await WslcInterop.RunAsync($"exec {Container} tlmgr --version", 30_000, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return r.IsSuccess && r.Stdout.Contains("tlmgr");
    }

    // search --all 混合输出描述、文件和重复包名，不能用于确定包名。仅传输需要的 TLPDB 字段。
    // pipefail 保留 tlmgr 的失败状态，绝不把中途失败的部分列表当作完整快照。
    public static async Task<IReadOnlyList<TexPackageInfo>> ReadDatabaseAsync(bool remote, CancellationToken ct = default)
    {
        var mode = remote ? "--remote" : "--local";
        var script = $"tlmgr dump-tlpdb {mode} | grep -E '^(name |category |shortdesc |depend | .*[.](sty|cls)$)'";
        // TL 2026 的远程库把大部分摘要拆到了单独的 catalogue 文件。只补全描述，不从中推断可安装项。
        if (remote)
            script += " && { grep -E '^(name |shortdesc )' $(kpsewhich -var-value=TEXMFROOT)/tlpkg/texlive-catalogue-only.tlpdb 2>/dev/null || true; }";
        var cmd = $"exec {Container} bash -o pipefail -c \"{script}\"";
        var result = await WslcInterop.RunAsync(cmd, remote ? 120_000 : 60_000, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        if (!result.IsSuccess) throw new InvalidOperationException(Error(result, remote));
        var packages = ParseDatabase(result.Stdout, !remote);
        if (packages.Count == 0)
            throw new InvalidDataException(remote ? "在线包库未返回有效数据，请重试。" : "本地宏包数据库为空，请检查服务镜像。");
        return packages;
    }

    internal static IReadOnlyList<TexPackageInfo> ParseDatabase(string dump, bool installed)
    {
        var packages = new Dictionary<string, TexPackageInfo>(Names);
        var requiredBy = new Dictionary<string, string>(Names);
        string name = "", category = "", desc = "";
        var files = new List<string>();
        void Finish()
        {
            // 平台二进制包（如 foo.x86_64-linux）由 tlmgr 随主包管理，不作为可操作条目。
            if ((category is "Package" or "ConTeXt") && IsPackageName(name))
                packages[name] = new(name, desc, installed, category) { Files = files.ToArray() };
            else if (!installed && category.Length == 0 && desc.Length > 0 &&
                     packages.TryGetValue(name, out var entry) && entry.ShortDesc.Length == 0)
                packages[name] = entry with { ShortDesc = desc };
        }

        using var reader = new StringReader(dump);
        while (reader.ReadLine() is { } line)
        {
            if (line.StartsWith("name ", StringComparison.Ordinal))
            {
                Finish();
                name = line[5..].Trim();
                category = desc = "";
                files.Clear();
            }
            else if (line.StartsWith("category ", StringComparison.Ordinal)) category = line[9..].Trim();
            else if (line.StartsWith("shortdesc ", StringComparison.Ordinal)) desc = line[10..].Trim();
            else if (installed && line.StartsWith("depend ", StringComparison.Ordinal))
            {
                var dependency = line[7..].Trim();
                if (category == "Collection") requiredBy[dependency] = name;
                else if (!Names.Equals(name, dependency)) requiredBy.TryAdd(dependency, name);
            }
            else if (line.StartsWith(' ') && (line.EndsWith(".sty", StringComparison.Ordinal) || line.EndsWith(".cls", StringComparison.Ordinal)))
                files.Add(line[(line.LastIndexOf('/') + 1)..].Trim());
        }
        Finish();
        foreach (var package in packages.Values) package.RequiredBy = requiredBy.GetValueOrDefault(package.Name);
        return packages.Values.ToArray();
    }

    public static IReadOnlyList<TexPackageInfo> Filter(IEnumerable<TexPackageInfo> packages, string keyword)
    {
        var term = keyword.Trim();
        const StringComparison cmp = StringComparison.OrdinalIgnoreCase;
        int Rank(TexPackageInfo p)
        {
            if (term.Length == 0 || Names.Equals(p.Name, term)) return 0;
            if (p.Files.Any(f => Names.Equals(f, term) || Names.Equals(Path.GetFileNameWithoutExtension(f), term))) return 1;
            if (p.Name.StartsWith(term, cmp)) return 2;
            if (p.Name.Contains(term, cmp)) return 3;
            if (p.ShortDesc.Contains(term, cmp)) return 4;
            return p.Files.Any(f => f.Contains(term, cmp)) ? 5 : 6;
        }
        return packages.Select(p => (Package: p, Rank: Rank(p))).Where(x => x.Rank < 6)
            .OrderBy(x => x.Rank).ThenBy(x => x.Package.Name, Names).Select(x => x.Package).ToArray();
    }

    public static async Task<IReadOnlyList<TexPackageInfo>> SearchAsync(string keyword, int limit = 60, CancellationToken ct = default)
    {
        IEnumerable<TexPackageInfo> items = await ReadDatabaseAsync(false, ct).ConfigureAwait(false);
        if (!string.IsNullOrWhiteSpace(keyword))
            items = items.UnionBy(await ReadDatabaseAsync(true, ct).ConfigureAwait(false), p => p.Name, Names);
        return Filter(items, keyword).Take(limit).ToArray();
    }

    public static async Task<IReadOnlyList<string>> GetInstalledNamesAsync(CancellationToken ct = default) =>
        (await ReadDatabaseAsync(false, ct).ConfigureAwait(false)).Select(x => x.Name).OrderBy(x => x, Names).ToArray();

    public static async Task<bool> IsInstalledAsync(string name, CancellationToken ct = default) =>
        (await GetInstalledNamesAsync(ct).ConfigureAwait(false)).Contains(name.Trim(), Names);

    private static string Error(WslResult result, bool remote)
    {
        var text = result.Stderr + "\n" + result.Stdout;
        if (text.Contains("WSLC_E_CONTAINER_NOT_RUNNING") || text.Contains("未运行") ||
            text.Contains("not running", StringComparison.OrdinalIgnoreCase) || text.Contains("WSLC_E_CONTAINER_NOT_FOUND") ||
            text.Contains("no such container", StringComparison.OrdinalIgnoreCase))
            return "请先在服务页启动 Ayakaleaf，再刷新宏包列表。";
        if (text.Contains("older than remote repository", StringComparison.OrdinalIgnoreCase))
            return "容器内的 TeX Live 与在线包库年份不匹配，请使用对应年份的镜像或包库。";
        if (text.Contains("could not connect", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("could not resolve", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("cannot download", StringComparison.OrdinalIgnoreCase) ||
            text.Contains("failed to connect", StringComparison.OrdinalIgnoreCase))
            return "无法连接 TeX Live 在线包库，请检查网络或镜像地址后重试。";
        if (result.ExitCode == -1 && string.IsNullOrWhiteSpace(result.Stderr))
            return "操作超时，请刷新后核对实际状态。";
        var line = text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries)
            .FirstOrDefault(l => !l.StartsWith('[') && !l.StartsWith("tlmgr: package repository") &&
                !l.StartsWith("start load ") && !l.StartsWith("finish load ") && !l.StartsWith('='));
        return (remote ? "在线包库操作失败。" : "") + (line ?? $"tlmgr 退出码 {result.ExitCode}");
    }

    public static async Task<PackageOperationResult> InstallAsync(IEnumerable<string> names,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        using var operation = DiskMaintenanceService.BeginOperation();
        return await InstallCoreAsync(names, progress, false, ct).ConfigureAwait(false);
    }

    private static async Task<PackageOperationResult> InstallCoreAsync(IEnumerable<string> names,
        IProgress<string>? progress, bool restoring, CancellationToken ct)
    {
        var requested = names.Select(n => n.Trim()).Distinct(Names).ToArray();
        if (requested.Any(n => !IsPackageName(n))) return PackageOperationResult.Fail("无效的宏包名或不支持的集合。");
        var installed = await GetInstalledNamesAsync(ct).ConfigureAwait(false);
        var pending = requested.Except(installed, Names).ToArray();
        if (pending.Length == 0) return PackageOperationResult.Ok("宏包已安装。");

        var command = $"exec {Container} tlmgr install {string.Join(" ", pending)}";
        var result = await RunAsync(command, progress, ct).ConfigureAwait(false);
        if (!result.IsSuccess && IsTlmgrOutdated(result.Stdout + result.Stderr))
        {
            progress?.Report("正在更新 TeX Live 宏包管理器…");
            var update = await RunAsync($"exec {Container} tlmgr update --self", progress, ct).ConfigureAwait(false);
            if (!update.IsSuccess) return PackageOperationResult.Fail(Error(update, true));
            progress?.Report("正在重试安装…");
            result = await RunAsync(command, progress, ct).ConfigureAwait(false);
        }

        var after = await GetInstalledNamesAsync(ct).ConfigureAwait(false);
        var missing = pending.Except(after, Names).ToArray();
        var added = pending.Intersect(after, Names).ToArray();
        var warning = !restoring && added.Length > 0 ? UpdateManifest(added, null) : "";
        if (!result.IsSuccess) return PackageOperationResult.Fail(Error(result, true) + warning);
        return missing.Length == 0 ? PackageOperationResult.Ok("安装完成，重新编译即可使用。" + warning)
            : PackageOperationResult.Fail("未确认安装：" + string.Join(", ", missing) + warning);
    }

    private static bool IsTlmgrOutdated(string text) =>
        text.Contains("tlmgr itself needs to be updated", StringComparison.OrdinalIgnoreCase) ||
        text.Contains("update --self", StringComparison.OrdinalIgnoreCase);

    private static async Task<WslResult> RunAsync(string command, IProgress<string>? progress, CancellationToken ct)
    {
        var result = await WslcInterop.RunStreamingAsync(command, line =>
        {
            if (line.StartsWith('[') || line.StartsWith("tlmgr: ") || line.StartsWith("running "))
                progress?.Report(line.Trim());
        }, null, InstallTimeoutMs, ct).ConfigureAwait(false);
        ct.ThrowIfCancellationRequested();
        return result;
    }

    public static async Task<PackageOperationResult> RemoveAsync(string name,
        IProgress<string>? progress = null, CancellationToken ct = default)
    {
        using var operation = DiskMaintenanceService.BeginOperation();
        name = name.Trim();
        if (!IsPackageName(name)) return PackageOperationResult.Fail("无效的宏包名或不支持的集合。");
        var installed = await ReadDatabaseAsync(false, ct).ConfigureAwait(false);
        var item = installed.FirstOrDefault(p => Names.Equals(p.Name, name));
        if (item == null) return PackageOperationResult.Fail("未安装该宏包，请刷新列表。");
        if (item.Protection != null) return PackageOperationResult.Fail($"{item.Name} {item.Protection}，无法单独卸载。");

        var result = await RunAsync($"exec {Container} tlmgr remove {item.Name}", progress, ct).ConfigureAwait(false);
        if (await IsInstalledAsync(item.Name, ct).ConfigureAwait(false))
            return PackageOperationResult.Fail(result.IsSuccess ? "卸载后仍检测到该宏包。" : Error(result, false));
        var warning = UpdateManifest(Array.Empty<string>(), item.Name);
        return result.IsSuccess ? PackageOperationResult.Ok("已卸载。" + warning) : PackageOperationResult.Fail(Error(result, false) + warning);
    }

    // 只记录用户主动补装的包，依赖由 tlmgr 解析。读写与服务重建共用磁盘操作锁。
    internal static string[] TrackedPackages() => File.Exists(Manifest)
        ? File.ReadAllLines(Manifest).Where(IsPackageName).Distinct(Names).ToArray()
        : Array.Empty<string>();

    private static string UpdateManifest(IEnumerable<string> added, string? removed)
    {
        try
        {
            var previous = TrackedPackages();
            if (removed != null && !previous.Contains(removed, Names)) return "";
            var names = previous.Concat(added).Where(n => !Names.Equals(n, removed)).Distinct(Names).OrderBy(n => n, Names);
            Directory.CreateDirectory(Path.GetDirectoryName(Manifest)!);
            var temp = Manifest + ".tmp";
            File.WriteAllLines(temp, names);
            File.Move(temp, Manifest, true);
            return "";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return "\n自动恢复清单保存失败：" + ex.Message;
        }
    }

    internal static async Task<PackageOperationResult> RestoreAsync(CancellationToken ct)
    {
        using var operation = DiskMaintenanceService.BeginOperation();
        var names = TrackedPackages();
        if (names.Length == 0) return PackageOperationResult.Ok("");
        return await InstallCoreAsync(names, null, true, ct).ConfigureAwait(false);
    }
}
