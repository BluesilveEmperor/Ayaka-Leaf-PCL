using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using PCL.Core.Ayakaleaf.Agent;
using PCL.Core.Logging;

namespace PCL.Core.Ayakaleaf;

public sealed record SyncDocument(string DocId, long Version, string Text, bool Writable);
public sealed record SyncActivity(DateTime AtUtc, string Action, string Path, string Detail);
public sealed record SyncConflict(string Id, DateTime AtUtc, string Path, string Backup, string? Original, string Local,
    string? Draft = null, SyncDocument? Compared = null);
public sealed record SyncReview(SyncConflict Conflict, SyncDocument Remote, string Draft, bool Rebased);

public static partial class FolderSyncService
{
    // 基线、草稿与活动不放入项目目录。不同项目、目录和启动器账号分别保存。
    internal static string ReviewRoot { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Ayakaleaf", "Sync");
    private static string ReviewDirectory(SyncBinding binding) => Path.Combine(ReviewRoot,
        HashText(binding.UserName + "\0" + binding.ProjectId + "\0" + binding.LocalPath.ToUpperInvariant()));

    private static void CheckReviewRoot(string path)
    {
        if (SamePath(ReviewRoot, path) || IsAncestorPath(path, ReviewRoot) || IsAncestorPath(ReviewRoot, path))
            throw new InvalidOperationException("同步目录不可与私有草稿目录重叠。");
    }

    private static void RequireOwner(SyncBinding binding)
    {
        if (string.IsNullOrEmpty(binding.UserName) || binding.UserName != OverleafProjectContentService.CurrentUser)
            throw new InvalidOperationException("请切换回建立绑定的本地账号。");
    }

    private static void SavePrivate(string file, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        var temp = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, content);
            File.Move(temp, file, overwrite: true);
        }
        finally { if (File.Exists(temp)) File.Delete(temp); }
    }

    private static string BasePath(SyncBinding b, string path) =>
        Path.Combine(ReviewDirectory(b), HashText(path.ToUpperInvariant()) + ".base");

    private static void Remember(SyncBinding b, string path, string? text)
    {
        if (text == null) return;
        try { SavePrivate(BasePath(b, path), text.Replace("\r\n", "\n")); }
        catch (Exception ex) { LogWrapper.Warn(ex, "[Ayakaleaf] 无法缓存合并基线，将使用全文对照"); }
    }

    private static string? ReadText(string file) => DecodeDocument(File.ReadAllBytes(file))?.Replace("\r\n", "\n");

    private static string ConflictPath(SyncBinding b, string id)
    {
        if (!Guid.TryParseExact(id, "N", out _)) throw new InvalidDataException("冲突编号无效。");
        return Path.Combine(ReviewDirectory(b), id + ".conflict");
    }

    private static void TrackConflict(BindingRuntime rt, string path, string backup, string? baseline)
    {
        var b = rt.Binding;
        var copy = Path.GetRelativePath(b.LocalPath, backup).Replace('\\', '/');
        Record(rt, "冲突", path, "本地副本 " + copy);
        if (!IsDocFile(path)) return;
        try
        {
            var local = ReadText(backup);
            if (local == null) return;
            var file = BasePath(b, path);
            var original = baseline != null && File.Exists(file) ? File.ReadAllText(file) : null;
            if (original != null && HashText(original) != baseline) original = null;
            var item = new SyncConflict(Guid.NewGuid().ToString("N"), DateTime.UtcNow, path, copy, original, local);
            SavePrivate(ConflictPath(b, item.Id), JsonSerializer.Serialize(item));
        }
        catch (Exception ex) { RaiseError(rt, "无法登记冲突，请保留本地副本。" + ex.Message); }
    }

    private static SyncConflict LoadConflict(SyncBinding b, string id)
    {
        var item = JsonSerializer.Deserialize<SyncConflict>(File.ReadAllText(ConflictPath(b, id)));
        if (item == null || item.Id != id || NormalizeRelativePath(item.Path) != item.Path ||
            string.IsNullOrEmpty(item.Path) || IsExcludedLocalFile(item.Path) || !IsDocFile(item.Path))
            throw new InvalidDataException("冲突记录无效。");
        return item;
    }

    public static IReadOnlyList<SyncConflict> GetConflicts(SyncBinding b)
    {
        RequireOwner(b);
        var dir = ReviewDirectory(b);
        if (!Directory.Exists(dir)) return [];
        var list = new List<SyncConflict>();
        foreach (var file in Directory.EnumerateFiles(dir, "*.conflict"))
        {
            try { list.Add(LoadConflict(b, Path.GetFileNameWithoutExtension(file))); }
            catch (Exception ex) { LogWrapper.Warn(ex, "[Ayakaleaf] 无法读取冲突记录"); }
        }
        return list.OrderByDescending(x => x.AtUtc).ToList();
    }

    private static string ActivityFile(SyncBinding b) => Path.Combine(ReviewDirectory(b), "activity.json");

    public static IReadOnlyList<SyncActivity> GetActivity(SyncBinding b)
    {
        RequireOwner(b);
        return ReadActivity(b);
    }

    private static List<SyncActivity> ReadActivity(SyncBinding b)
    {
        var path = ActivityFile(b);
        return File.Exists(path) ? JsonSerializer.Deserialize<List<SyncActivity>>(File.ReadAllText(path)) ?? [] : [];
    }

    private static void Record(BindingRuntime rt, string action, string path, string detail = "")
    {
        if (rt.Pending.Count >= 500) rt.Pending.Dequeue();
        rt.Pending.Enqueue(new SyncActivity(DateTime.UtcNow, action, path, detail));
    }

    private static void FlushActivity(BindingRuntime rt)
    {
        if (rt.Pending.Count == 0) return;
        try
        {
            var b = rt.Binding;
            var entries = rt.Pending.Reverse().Concat(ReadActivity(b)).Take(500).ToList();
            SavePrivate(ActivityFile(b), JsonSerializer.Serialize(entries));
            rt.Pending.Clear();
        }
        catch (Exception ex) { LogWrapper.Warn(ex, "[Ayakaleaf] 无法保存同步活动"); }
    }

    public static async Task<SyncReview> OpenReviewAsync(SyncBinding b, string id, CancellationToken ct = default)
    {
        RequireOwner(b);
        var item = LoadConflict(b, id);
        var remote = await OverleafProjectContentService.ReadSyncDocAsync(b.ProjectId, item.Path,
            item.Compared?.DocId, b.UserName, ct).ConfigureAwait(false);
        var changed = item.Compared != null && item.Compared.Text != remote.Text;
        if (changed && item.Draft != null && SyncTextMerge.Unresolved(item.Draft))
            return new SyncReview(item, item.Compared! with { Writable = false }, item.Draft, true);
        var draft = item.Draft == null ? SyncTextMerge.Merge(item.Original, item.Local, remote.Text)
            : changed ? SyncTextMerge.Merge(item.Compared!.Text, item.Draft, remote.Text) : item.Draft;
        return new SyncReview(item, remote, draft, changed);
    }

    public static void SaveDraft(SyncBinding b, SyncReview review, string draft)
    {
        RequireOwner(b);
        var item = LoadConflict(b, review.Conflict.Id);
        SavePrivate(ConflictPath(b, item.Id), JsonSerializer.Serialize(item with
        {
            Draft = draft.Replace("\r\n", "\n"), Compared = review.Remote
        }));
    }

    // 仅关闭本地待处理项。原始 .conflict 副本始终由用户决定何时清理。
    public static void DismissConflict(SyncBinding b, string id)
    {
        RequireOwner(b);
        File.Delete(ConflictPath(b, id));
    }

    public static async Task ApplyReviewAsync(SyncBinding b, SyncReview review, string draft, CancellationToken ct = default)
    {
        RequireOwner(b);
        if (!review.Remote.Writable) throw new InvalidOperationException("仅编辑成员可提交合并。");
        if (SyncTextMerge.Unresolved(draft)) throw new InvalidOperationException("请先处理草稿中的冲突标记。");
        BindingRuntime rt;
        lock (RuntimeGate)
            rt = Runtimes.GetValueOrDefault(b.BindingId) ?? throw new InvalidOperationException("绑定已解除。");
        using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(ct, rt.Stopped.Token);
        ct = lifetime.Token;
        await rt.CycleLock.WaitAsync(ct).ConfigureAwait(false);
        var path = review.Conflict.Path;
        bool submitted = false;
        try
        {
            SaveDraft(b, review, draft);
            draft = draft.Replace("\r\n", "\n");
            CheckLocalTarget(b.LocalPath, ManifestFileName);
            CheckLocalTarget(b.LocalPath, path);
            var target = Path.Combine(b.LocalPath, path);
            var manifest = LoadManifest(b);
            var previous = manifest.Files.FirstOrDefault(e => SamePath(e.Path, path))?.Sha256;
            if (!File.Exists(target) || previous != HashFile(target, path))
                throw new InvalidOperationException("本地正本另有修改，请先同步，再重新对照。");
            await OverleafProjectContentService.WriteSyncDocAsync(b.ProjectId, path, review.Remote, draft,
                true, b.UserName, ct).ConfigureAwait(false);
            submitted = true;
            Record(rt, "合并已提交", path, "已通过协作版本检查");
            ct.ThrowIfCancellationRequested();
            CheckLocalTarget(b.LocalPath, path);
            var temp = Path.GetTempFileName();
            try
            {
                File.WriteAllText(temp, draft);
                if (ApplyRemoteFile(temp, target, path, previous, out var backup))
                {
                    TrackConflict(rt, path, backup!, previous);
                    RaiseNotice(SyncNoticeKind.Conflict, rt, $"「{path}」提交期间本地再次保存，已另存冲突副本。");
                }
            }
            finally { File.Delete(temp); }
            AddManifestEntry(manifest, path, HashText(draft));
            manifest.LastSyncAtUtc = DateTime.UtcNow;
            SaveManifest(b, manifest);
            Remember(b, path, draft);
            b.LastSyncAtUtc = manifest.LastSyncAtUtc;
            SaveBinding(b);
            DismissConflict(b, review.Conflict.Id);
        }
        catch (Exception ex)
        {
            if (submitted)
            {
                Record(rt, "本地更新未完成", path, ex.Message);
                throw new IOException("合并已提交，更新本地副本失败。请重新同步并核对，避免重复提交。", ex);
            }
            Record(rt, "合并未完成", path, ex.Message);
            throw;
        }
        finally
        {
            FlushActivity(rt);
            rt.CycleLock.Release();
        }
    }
}
