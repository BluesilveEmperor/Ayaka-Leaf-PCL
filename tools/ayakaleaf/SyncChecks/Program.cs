using System.IO.Compression;
using System.Text;
using PCL.Core.Ayakaleaf;
using Remote = PCL.Core.Ayakaleaf.Agent.OverleafProjectContentService;
using Sync = PCL.Core.Ayakaleaf.FolderSyncService;

static void Check(bool pass, string label)
{
    if (!pass) throw new Exception(label);
    Console.WriteLine("PASS " + label);
}

var dir = Directory.CreateTempSubdirectory("ayaka-sync-test-");
string FileAt(string name) => Path.Combine(dir.FullName, name);
var main = FileAt("main.tex");
var reviews = Directory.CreateTempSubdirectory("ayaka-reviews-test-");
Sync.ReviewRoot = reviews.FullName;
try
{
    var binding = new SyncBinding { BindingId = "test", ProjectId = new string('a', 24), LocalPath = dir.FullName, Paused = true };
    PCL.Core.App.Config.Ayakaleaf.SyncBindings = [binding];
    Sync.StartAll();
    Task<SyncCycleStats> Run() => Sync.SyncNowAsync(binding.BindingId);
    Directory.CreateDirectory(FileAt(".git"));
    File.WriteAllText(FileAt(".git/config"), "private");
    File.WriteAllText(FileAt("main.conflict-20270101-000000-2.tex"), "private");
    File.WriteAllText(FileAt(".gitignore"), "build");
    AyakaleafService.Online = false;
    try { await Run(); throw new Exception("offline sync succeeded"); }
    catch (InvalidOperationException) { Check(!File.Exists(main), "offline manual sync reports failure"); }
    AyakaleafService.Online = true;
    var first = await Run();
    Check(first.Pulled == 1 && first.Pushed == 1 && binding.Paused, "manual sync while paused");
    Check(Remote.Data.Count == 2 && Remote.Data.ContainsKey(".gitignore"), "exclude Git metadata and numbered conflict copies");

    File.WriteAllText(FileAt("extra.tex"), "new");
    Remote.DuringUpload = () => File.WriteAllText(FileAt("extra.tex"), "edited");
    Check((await Run()).Pushed == 1 && Remote.Data["extra.tex"] == "new", "new upload uses snapshot");
    Check((await Run()).Pushed == 1 && Remote.Data["extra.tex"] == "edited", "new upload preserves later save");
    File.WriteAllText(main, "second\r\n");
    Remote.DuringWrite = () => File.WriteAllText(main, "third");
    var sent = await Run();
    Check(sent.Pushed == 1 && Remote.Data["main.tex"] == "second\n", "save during upload");
    Check((await Run()).Pushed == 1 && Remote.Data["main.tex"] == "third", "next cycle sends latest save");
    Remote.Data["main.tex"] = "same\n";
    File.WriteAllText(main, "same\r\n", Encoding.UTF8);
    Check(await Run() == SyncCycleStats.Empty && File.ReadAllText(main) == "same\r\n", "matching edits preserve local line endings");
    File.WriteAllBytes(main, [0xff, 0xfe, 0x41]);
    Check((await Run()).Errors == 1 && Remote.Data["main.tex"] == "same\n", "invalid text cannot overwrite remote");
    File.WriteAllText(main, "local");
    Remote.Data["main.tex"] = "remote";
    Check((await Run()).Conflicts == 1 && File.ReadAllText(main) == "remote" &&
        Directory.GetFiles(dir.FullName, "*.conflict-*").Any(f => File.ReadAllText(f) == "local"), "retain both edits");
    Remote.Data.Remove("extra.tex");
    Check(await Run() == SyncCycleStats.Empty && File.ReadAllText(FileAt("extra.tex")) == "edited",
        "remote deletion keeps local copy");
    File.WriteAllText(FileAt("extra.tex"), "unsent");
    Check((await Run()).Errors == 1 && !Remote.Data.ContainsKey("extra.tex"), "edit after remote deletion is reported");
    Remote.Data["extra.tex"] = "unsent";
    await Run();
    Remote.Data[".git/config"] = "unexpected";
    Check(await Run() == SyncCycleStats.Empty && File.ReadAllText(FileAt(".git/config")) == "private", "remote cannot overwrite Git metadata");
    Remote.Data.Remove(".git/config");
    Remote.Data["MAIN.tex"] = "collision";
    try { await Run(); throw new Exception("ambiguous names"); }
    catch (InvalidDataException) { Check(File.ReadAllText(main) == "remote", "case collision stops before overwrite"); }
    Remote.Data.Remove("MAIN.tex");
    var source = FileAt("late.remote");
    var target = FileAt("late.tex");
    File.WriteAllText(source, "newer remote");
    File.WriteAllText(target, "before");
    var previous = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData("before"u8));
    File.WriteAllText(target, "just saved");
    Check(Sync.ApplyRemoteFile(source, target, "late.tex", previous) &&
        File.ReadAllText(target) == "newer remote" &&
        Directory.GetFiles(dir.FullName, "late.conflict-*").Any(f => File.ReadAllText(f) == "just saved"),
        "save between scan and remote replacement");
    File.Delete(source);
    File.Delete(target);
    File.WriteAllText(main, "saved before pull");
    Remote.Data["main.tex"] = "saved by collaborator";
    var conflict = await Run();
    Check(conflict.Conflicts == 1 && Directory.GetFiles(dir.FullName, "*.conflict-*")
        .Any(f => File.ReadAllText(f) == "saved before pull"), "local version is retained on atomic replacement");
    File.WriteAllText(main, "writing");
    Remote.AfterDownload = () => Remote.Data["main.tex"] = "new remote edit";
    Check((await Run()).Errors == 1 && Remote.Data["main.tex"] == "new remote edit" &&
        File.ReadAllText(main) == "writing", "stale ZIP cannot overwrite newer server edit");
    Check((await Run()).Conflicts == 1 && File.ReadAllText(main) == "new remote edit", "stale ZIP retry keeps both edits");
    Check(SyncTextMerge.Merge("a\nb\nc", "A\nb\nc", "a\nb\nC") == "A\nb\nC",
        "independent edits merge without markers");
    var marked = SyncTextMerge.Merge("a\nb\nc\n", "A\nb\nX\n", "B\nb\nY\n");
    Check(SyncTextMerge.Unresolved(marked) &&
        SyncTextMerge.ChooseNext(SyncTextMerge.ChooseNext(marked, true), false) == "A\nb\nY\n",
        "resolve separate overlaps without losing final newline");
    Check(SyncTextMerge.ChooseNext(SyncTextMerge.Merge("a\nb", "a\nX\nb", "a\nY\nb"), null) == "a\nX\nY\nb",
        "simultaneous insertion keeps both");
    Check(SyncTextMerge.ChooseNext(SyncTextMerge.Merge("a\nb", "a", "a\nB"), true) == "a",
        "deletion versus replacement");
    Check(SyncTextMerge.Unresolved(SyncTextMerge.Merge(null, "a", "b")), "no common snapshot requires confirmation");
    var item = Sync.GetConflicts(binding).Single(c => c.Local == "writing");
    Check(item.Original == "saved by collaborator", "baseline captured before remote replacement");
    var review = await Sync.OpenReviewAsync(binding, item.Id);
    try { await Sync.ApplyReviewAsync(binding, review, review.Draft); throw new Exception("markers submitted"); }
    catch (InvalidOperationException) { Check(Remote.Data["main.tex"] == "new remote edit", "markers block publication"); }
    Sync.SaveDraft(binding, review, "draft");
    Check((await Sync.OpenReviewAsync(binding, item.Id)).Draft == "draft" &&
        !File.ReadAllText(FileAt(".ayaka-sync.json")).Contains("draft") && Remote.Data.Count == 3,
        "draft stays private and survives reopening");
    Remote.Writable = false;
    try { await Sync.ApplyReviewAsync(binding, review, "denied"); throw new Exception("permission"); }
    catch (InvalidOperationException) { Check(Remote.Data["main.tex"] == "new remote edit", "access revoked after open"); }
    var readOnly = await Sync.OpenReviewAsync(binding, item.Id);
    Check(!readOnly.Remote.Writable && readOnly.Draft == "denied", "read only review retains draft");
    Remote.Writable = true;
    Remote.BeforeWrite = () => Remote.Data["main.tex"] = "concurrent";
    try { await Sync.ApplyReviewAsync(binding, review, "new draft"); throw new Exception("stale publication"); }
    catch (InvalidOperationException) { Check(Remote.Data["main.tex"] == "concurrent", "new edit inside write window blocks merge"); }
    var updated = await Sync.OpenReviewAsync(binding, item.Id);
    Check(updated.Rebased && updated.Draft.Contains("new draft") && updated.Draft.Contains("concurrent"),
        "reopen compares saved draft with latest collaborator edit");
    File.WriteAllText(main, "unsent local");
    try { await Sync.ApplyReviewAsync(binding, updated, "final"); throw new Exception("lost unsaved local"); }
    catch (InvalidOperationException) { Check(File.ReadAllText(main) == "unsent local", "merge does not overwrite unsent local edit"); }
    File.WriteAllText(main, "new remote edit");
    await Sync.ApplyReviewAsync(binding, updated, "final");
    Check(Remote.Data["main.tex"] == "final" && File.ReadAllText(main) == "final" &&
        Sync.GetConflicts(binding).All(c => c.Id != item.Id) && File.Exists(FileAt(item.Backup)) &&
        await Run() == SyncCycleStats.Empty, "commit advances manifest, clears review and keeps original backup");
    Check(Sync.GetActivity(binding).Any(a => a.Action == "合并已提交" && a.Path == "main.tex") &&
        Sync.GetActivity(binding).Any(a => a.Action == "冲突"), "local activity records merge and conflict");
    Remote.CurrentUser = "other";
    try { await Run(); throw new Exception("wrong user"); }
    catch (InvalidOperationException) { Check(Remote.Data["main.tex"] == "final", "account switch blocks upload"); }
    Remote.CurrentUser = "host";
    File.WriteAllText(main, "my edit");
    Remote.BeforeWrite = () => Remote.Data["main.tex"] = "new remote edit";
    Check((await Run()).Errors == 1 && Remote.Data["main.tex"] == "new remote edit", "ordinary sync checks version under lock");
    await Run();
    var old = binding.BindingId;
    Sync.Unbind(old);
    Remote.Data["main.tex"] = "different project";
    Remote.FailLogin = true;
    try { await Sync.BindAsync(dir.FullName, new string('b', 24), "second"); throw new Exception("false success"); }
    catch (IOException) { Check(Sync.GetBindings().Count == 0, "failed initial login rolls back binding"); }
    Remote.FailLogin = false;
    var rebound = await Sync.BindAsync(dir.FullName, new string('b', 24), "second");
    Sync.SetPaused(rebound.BindingId, true);
    Check(Directory.GetFiles(dir.FullName, "*.conflict-*").Any(f => File.ReadAllText(f) == "new remote edit") &&
        File.ReadAllText(main) == "different project", "old manifest cannot authorize overwriting a different project");
    binding = rebound;
    File.WriteAllText(main, "final");
    Remote.DuringWrite = () => Sync.Unbind(binding.BindingId);
    try { await Run(); } catch (OperationCanceledException) { }
    Check(Sync.GetBindings().Count == 0, "unbind during write");
}
finally
{
    Sync.StopAll();
    dir.Delete(true);
    reviews.Delete(true);
}

// 本地替身只替换边界依赖，直接执行生产同步周期。
namespace PCL.Core.App
{
    static class Config { internal static class Ayakaleaf { public static List<SyncBinding> SyncBindings { get; set; } = []; } }
}
namespace PCL.Core.Logging
{
    static class LogWrapper
    {
        public static void Info(string message) { }
        public static void Warn(string message) { }
        public static void Warn(Exception ex, string message) { }
    }
}
namespace PCL.Core.Users { }
namespace PCL.Core.Ayakaleaf
{
    static class WslcInterop
    {
        public static bool IsAvailable => true;
        public static Task<bool> VerifyContainerPathRoundtripAsync(string container, string path, CancellationToken ct) => Task.FromResult(true);
    }
    static class AyakaleafService
    {
        public static bool Online = true;
        public const string OverleafContainer = "test";
        public static Task<bool> IsContainerRunningAsync(string container) => Task.FromResult(Online);
    }
}
namespace PCL.Core.Ayakaleaf.Agent
{
    sealed class ProjectTree
    {
        public string RootFolderId => "root";
        public Dictionary<string,string> Docs => Remote.Data.Keys.ToDictionary(k => k);
        public Dictionary<string,string> Files { get; } = [];
    }
    static class OverleafProjectContentService
    {
        public static Dictionary<string,string> Data = new() { ["main.tex"] = "first" };
        public static Action? DuringWrite, DuringUpload;
        public static bool IsDocFile(string path) => path.EndsWith(".tex", StringComparison.OrdinalIgnoreCase);
        public static bool FailLogin;
        public static Action? AfterDownload;
        public static Task<string> LoginSessionAsync(CancellationToken ct) =>
            FailLogin ? Task.FromException<string>(new IOException("simulated login error")) : Task.FromResult("session");
        public static string CurrentUser = "host";
        public static bool Writable = true;
        public static Action? BeforeWrite;
        public static Task<SyncDocument> ReadSyncDocAsync(string projectId, string path, string? docId, string user, CancellationToken ct) =>
            Task.FromResult(new SyncDocument(path, 1, Data[path], Writable));
        public static Task<(string,string)> GetUploadSessionAsync(CancellationToken ct) => Task.FromResult(("session","csrf"));
        public static Task<ProjectTree?> GetProjectTreeAsync(string id, CancellationToken ct) => Task.FromResult<ProjectTree?>(new());
        public static Task<byte[]> DownloadProjectZipAsync(string sid, string id, CancellationToken ct)
        {
            using var stream = new MemoryStream();
            using (var zip = new ZipArchive(stream, ZipArchiveMode.Create, true))
            {
                foreach (var (key, value) in Data)
                {
                    using var writer = new StreamWriter(zip.CreateEntry(key).Open());
                    writer.Write(value);
                }
            }
            AfterDownload?.Invoke();
            AfterDownload = null;
            return Task.FromResult(stream.ToArray());
        }
        public static Task WriteSyncDocAsync(string projectId, string docId, SyncDocument remote,
            string content, bool merge, string user, CancellationToken ct)
        {
            BeforeWrite?.Invoke();
            BeforeWrite = null;
            if (!Writable || remote.Text != Data[docId]) throw new InvalidOperationException("conflict");
            Data[docId] = content.Replace("\r\n", "\n");
            DuringWrite?.Invoke();
            DuringWrite = null;
            return Task.CompletedTask;
        }
        public static Task UploadFileFromPathAsync(string sid, string csrf, string id, string root, string name,
            string path, CancellationToken ct)
        {
            DuringUpload?.Invoke();
            DuringUpload = null;
            Data.Add(name, File.ReadAllText(path));
            return Task.CompletedTask;
        }
    }
}
