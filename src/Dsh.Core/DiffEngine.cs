namespace Dsh;

public abstract record DiffOp {
  public sealed record Equal(string Text) : DiffOp;
  public sealed record Add(string Text) : DiffOp;
  public sealed record Remove(string Text) : DiffOp;
}

public struct DiffHunk {
  public int OldStart { get; set; }
  public int NewStart { get; set; }
  public List<DiffOp> Ops { get; set; }

  public DiffHunk(int oldStart, int newStart, List<DiffOp> ops) {
    OldStart = oldStart;
    NewStart = newStart;
    Ops = ops;
  }
}

public static class DiffEngine {
  public static List<DiffHunk> Diff(string oldText, string @new, int context = 3) {
    context = Math.Max(0, context);
    List<string> a = Lines(oldText);
    List<string> b = Lines(@new);
    int aStart = 0; int bStart = 0;
    int aEnd = a.Count; int bEnd = b.Count;
    while (aStart < aEnd && bStart < bEnd && a[aStart] == b[bStart]) { aStart++; bStart++; }
    while (aEnd > aStart && bEnd > bStart && a[aEnd - 1] == b[bEnd - 1]) { aEnd--; bEnd--; }
    string[] asub = a.Skip(aStart).Take(aEnd - aStart).ToArray();
    string[] bsub = b.Skip(bStart).Take(bEnd - bStart).ToArray();
    int n = asub.Length; int m = bsub.Length;
    if (n > 8000 || m > 8000 || (long)n * m > 4_000_000) {
      return new List<DiffHunk> {
        new DiffHunk(1, 1, new List<DiffOp> {
          new DiffOp.Remove($"(file too large to diff inline: {a.Count} to {b.Count} lines)"),
        }),
      };
    }
    List<(DiffOp Op, int OldLine, int NewLine)> ops = new List<(DiffOp Op, int OldLine, int NewLine)>();
    if (n == 0 && m == 0) {
    } else {
      int[] dp = new int[(n + 1) * (m + 1)];
      int At(int i, int j) => dp[i * (m + 1) + j];
      void Set(int i, int j, int v) => dp[i * (m + 1) + j] = v;
      for (int i = n - 1; i >= 0; i--)
        for (int j = m - 1; j >= 0; j--)
          Set(i, j, asub[i] == bsub[j] ? At(i + 1, j + 1) + 1 : Math.Max(At(i + 1, j), At(i, j + 1)));
      int i2 = 0; int j2 = 0;
      int oL = aStart + 1; int nL = bStart + 1;
      while (i2 < n && j2 < m) {
        if (asub[i2] == bsub[j2]) { ops.Add((new DiffOp.Equal(asub[i2]), oL, nL)); i2++; j2++; oL++; nL++; } else if (At(i2 + 1, j2) >= At(i2, j2 + 1)) { ops.Add((new DiffOp.Remove(asub[i2]), oL, nL)); i2++; oL++; } else { ops.Add((new DiffOp.Add(bsub[j2]), oL, nL)); j2++; nL++; }
      }
      while (i2 < n) { ops.Add((new DiffOp.Remove(asub[i2]), oL, nL)); i2++; oL++; }
      while (j2 < m) { ops.Add((new DiffOp.Add(bsub[j2]), oL, nL)); j2++; nL++; }
    }
    if (ops.Count == 0) return new List<DiffHunk>();

    List<int> changeIdx = new List<int>();
    for (int i = 0; i < ops.Count; i++)
      if (ops[i].Op is not DiffOp.Equal)
        changeIdx.Add(i);
    if (changeIdx.Count == 0) return new List<DiffHunk>();
    int firstChange = changeIdx[0];
    int lastChange = changeIdx[changeIdx.Count - 1];
    List<DiffHunk> hunks = new List<DiffHunk>();
    int hunkStart = Math.Max(0, firstChange - context);
    int idx = firstChange;
    while (idx <= lastChange) {
      int hunkEndChange = idx;
      int j = idx;
      while (j <= lastChange) {
        if (ops[j].Op is DiffOp.Equal) {
          int k = j;
          while (k <= lastChange && ops[k].Op is DiffOp.Equal) k++;
          if (k > lastChange || k - j > context * 2) break;
          j = k;
        } else { hunkEndChange = j; j++; }
      }
      int hunkEnd = Math.Min(ops.Count - 1, hunkEndChange + context);
      List<(DiffOp Op, int OldLine, int NewLine)> pre = new List<(DiffOp Op, int OldLine, int NewLine)>();
      if (hunkStart == 0) {
        for (int k = Math.Max(0, aStart - context); k < aStart; k++)
          pre.Add((new DiffOp.Equal(a[k]), k + 1, k - aStart + bStart + 1));
      }
      List<(DiffOp Op, int OldLine, int NewLine)> post = new List<(DiffOp Op, int OldLine, int NewLine)>();
      if (hunkEnd == ops.Count - 1) {
        for (int k = 0; k < Math.Min(context, a.Count - aEnd); k++)
          post.Add((new DiffOp.Equal(a[aEnd + k]), aEnd + k + 1, bEnd + k + 1));
      }
      hunks.Add(MakeHunk(pre.Concat(ops.GetRange(hunkStart, hunkEnd - hunkStart + 1)).Concat(post).ToList()));
      hunkStart = hunkEnd + 1;
      idx = hunkEnd + 1;
      while (idx <= lastChange && ops[idx].Op is DiffOp.Equal) idx++;
      if (idx <= lastChange) hunkStart = Math.Max(hunkStart, idx - context);
    }
    return hunks;
  }

  public static int LineCount(string text) => Lines(text).Count;

  private static List<string> Lines(string text) {
    if (text.Length == 0) return new List<string>();
    List<string> result = text.Split('\n').ToList();
    if (text.EndsWith("\n")) result.RemoveAt(result.Count - 1);
    return result;
  }

  private static DiffHunk MakeHunk(List<(DiffOp Op, int OldLine, int NewLine)> items) =>
      new(items.Count > 0 ? items[0].OldLine : 1,
          items.Count > 0 ? items[0].NewLine : 1,
          items.Select(i => i.Op).ToList());

  public static List<(string Tag, string Text)> Rows(List<DiffHunk> hunks) {
    List<(string, string)> outp = new List<(string, string)>();
    foreach (DiffHunk h in hunks) {
      outp.Add(("hunk", $"@@ -{h.OldStart} +{h.NewStart} @@"));
      foreach (DiffOp op in h.Ops) {
        switch (op) {
          case DiffOp.Equal e: outp.Add(("ctx", $"  {e.Text}")); break;
          case DiffOp.Add a: outp.Add(("add", $"+ {a.Text}")); break;
          case DiffOp.Remove r: outp.Add(("del", $"- {r.Text}")); break;
        }
      }
    }
    return outp;
  }

  public static (int Adds, int Removes) Counts(List<DiffHunk> hunks) {
    int a = 0; int r = 0;
    foreach (DiffHunk h in hunks)
      foreach (DiffOp op in h.Ops) {
        if (op is DiffOp.Add) a++;
        if (op is DiffOp.Remove) r++;
      }
    return (a, r);
  }
}
