using System;
using System.Collections.Generic;
using System.Linq;

namespace PCL.Core.Ayakaleaf;

/// <summary>逐行三方合并。两侧独立的改动写入草稿，重叠区间显式标记。</summary>
public static class SyncTextMerge
{
    public const string Start = "<<<<<<< 本地草稿";
    public const string Middle = "======= 协作分界";
    public const string End = ">>>>>>> 协作版本";

    public static bool Unresolved(string text) =>
        text.Contains(Start) || text.Contains(Middle) || text.Contains(End);

    private sealed record Edit(int From, int To, string[] Lines, bool Local);

    // 先裁掉相同首尾。大范围重排时改用整段对照，限制 LCS 矩阵的内存。
    private static IEnumerable<Edit> Diff(string[] before, string[] after, bool local)
    {
        int start = 0, a = before.Length, b = after.Length;
        while (start < a && start < b && before[start] == after[start]) start++;
        while (a > start && b > start && before[a - 1] == after[b - 1]) { a--; b--; }
        if (a == start || b == start || (long)(a - start) * (b - start) > 4_000_000)
        {
            if (a != start || b != start) yield return new Edit(start, a, after[start..b], local);
            yield break;
        }
        var lengths = new int[a - start + 1, b - start + 1];
        for (var i = a - start - 1; i >= 0; i--)
        for (var j = b - start - 1; j >= 0; j--)
            lengths[i, j] = before[start + i] == after[start + j] ? 1 + lengths[i + 1, j + 1]
                : Math.Max(lengths[i + 1, j], lengths[i, j + 1]);
        int x = start, y = start;
        while (x < a || y < b)
        {
            if (x < a && y < b && before[x] == after[y]) { x++; y++; continue; }
            int from = x, offset = y;
            while (x < a || y < b)
            {
                if (x < a && y < b && before[x] == after[y]) break;
                if (y == b || (x < a && lengths[x - start + 1, y - start] >= lengths[x - start, y - start + 1])) x++;
                else y++;
            }
            yield return new Edit(from, x, after[offset..y], local);
        }
    }

    public static string Merge(string? original, string local, string remote)
    {
        local = local.Replace("\r\n", "\n");
        remote = remote.Replace("\r\n", "\n");
        if (local == remote) return local;
        if (original == null) return $"{Start}\n{local}\n{Middle}\n{remote}\n{End}";
        var lines = original.Replace("\r\n", "\n").Split('\n');
        var edits = Diff(lines, local.Split('\n'), true).Concat(Diff(lines, remote.Split('\n'), false))
            .OrderBy(e => e.From).ThenBy(e => e.To).ToArray();
        var result = new List<string>();
        int cursor = 0;
        for (var i = 0; i < edits.Length;)
        {
            int first = i, from = edits[i].From, to = edits[i++].To;
            while (i < edits.Length && (edits[i].From < to || edits[i].From == from && from == to && edits[i].To == to))
                to = Math.Max(to, edits[i++].To);
            result.AddRange(lines[cursor..from]);
            cursor = to;
            if (first + 1 == i) { result.AddRange(edits[first].Lines); continue; }

            List<string> Side(bool left)
            {
                var part = new List<string>();
                int pos = from;
                for (int j = first; j < i; j++)
                {
                    var edit = edits[j];
                    if (edit.Local != left) continue;
                    part.AddRange(lines[pos..edit.From]);
                    part.AddRange(edit.Lines);
                    pos = edit.To;
                }
                part.AddRange(lines[pos..to]);
                return part;
            }

            var ours = Side(true);
            var theirs = Side(false);
            if (ours.SequenceEqual(theirs)) result.AddRange(ours);
            else
            {
                result.Add(Start);
                result.AddRange(ours);
                result.Add(Middle);
                result.AddRange(theirs);
                result.Add(End);
            }
        }
        result.AddRange(lines[cursor..]);
        return string.Join('\n', result);
    }

    /// <summary>处理下一处重叠。null 保留双方，true 保留本地，false 保留线上。</summary>
    public static string ChooseNext(string draft, bool? local)
    {
        var lines = draft.Replace("\r\n", "\n").Split('\n').ToList();
        int start = lines.IndexOf(Start), middle = lines.IndexOf(Middle), end = lines.IndexOf(End);
        if (start < 0 || middle <= start || end <= middle) return draft;
        lines.RemoveAt(end);
        if (local == true) lines.RemoveRange(middle + 1, end - middle - 1);
        lines.RemoveAt(middle);
        if (local == false) lines.RemoveRange(start + 1, middle - start - 1);
        lines.RemoveAt(start);
        return string.Join('\n', lines);
    }
}
