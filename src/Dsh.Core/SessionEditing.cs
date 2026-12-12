using System.Globalization;
using System.Text;

namespace Dsh;

public static class SessionEditing {
  public static List<int> TurnStarts(Session s) {
    List<int> list = new List<int>();
    for (int i = 0; i < s.Messages.Count; i++)
      if (s.Messages[i].Role == Role.User) list.Add(i);
    return list;
  }

  public static int TurnCount(Session s) => TurnStarts(s).Count;

  public static int? Turn(Guid messageID, Session s) {
    int i = s.Messages.FindIndex(m => m.Id == messageID);
    if (i < 0) return null;
    int idx = TurnStarts(s).FindLastIndex(start => start <= i);
    return idx >= 0 ? idx : null;
  }

  public static (Session Session, List<FileChange> Dropped)? Truncated(Session s, int keepingTurns) {
    List<int> starts = TurnStarts(s);
    List<int> wireStarts = new List<int>();
    for (int i = 0; i < s.Wire.Count; i++)
      if (s.Wire[i].Role == Role.User) wireStarts.Add(i);
    if (starts.Count != wireStarts.Count || keepingTurns < -1 || keepingTurns >= starts.Count) return null;
    if (keepingTurns + 1 >= starts.Count) return (s, new List<FileChange>());
    int cutMessage = starts[keepingTurns + 1];
    int cutTurn = s.Messages[cutMessage].Turn;
    Session copy = SessionStore.CloneSession(s);
    copy.Messages = s.Messages.Take(cutMessage).ToList();
    copy.Wire = s.Wire.Take(wireStarts[keepingTurns + 1]).ToList();
    copy.Changes = s.Changes.Where(c => c.Turn < cutTurn).ToList();
    copy.Updated = DateTimeOffset.UtcNow;
    return (copy, s.Changes.Where(c => c.Turn >= cutTurn).ToList());
  }

  public static string BranchTitle(string title) {
    int idx = title.LastIndexOf(" (", StringComparison.Ordinal);
    if (idx >= 0 && title.EndsWith(")", StringComparison.Ordinal)) {
      string inner = title.Substring(idx + 2, title.Length - idx - 3);
      if (int.TryParse(inner, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n))
        return title.Substring(0, idx) + " (" + (n + 1).ToString(CultureInfo.InvariantCulture) + ")";
    }
    return title + " (2)";
  }

  public static Session? Branch(Session s, int throughTurn) {
    if (Truncated(s, throughTurn) is not { } t) return null;
    Session copy = SessionStore.CloneSession(t.Session);
    copy.Id = Guid.NewGuid();
    copy.Title = BranchTitle(s.Title);
    copy.Created = DateTimeOffset.UtcNow;
    copy.Updated = DateTimeOffset.UtcNow;
    copy.ScheduledTaskID = null;
    copy.Running = false;
    return copy;
  }

  public sealed class RestorePlan : IEquatable<RestorePlan> {
    public abstract class Action {
      private Action() { }

      public sealed class Write : Action {
        public string Text { get; }
        public Write(string text) { Text = text; }
        public override bool Equals(object? obj) => obj is Write w && w.Text == Text;
        public override int GetHashCode() => Text.GetHashCode();
      }

      public sealed class Delete : Action {
        public static readonly Delete Instance = new();
        private Delete() { }
        public override bool Equals(object? obj) => obj is Delete;
        public override int GetHashCode() => typeof(Delete).GetHashCode();
      }
    }

    public List<(string Path, Action Action)> Restores { get; set; } = new();

    public List<string> Conflicts { get; set; } = new();

    public List<string> Unrestorable { get; set; } = new();

    public bool Equals(RestorePlan? other) =>
        other is not null
        && Restores.Select(r => r.Path).SequenceEqual(other.Restores.Select(r => r.Path))
        && Restores.Select(r => r.Action).SequenceEqual(other.Restores.Select(r => r.Action))
        && Conflicts.SequenceEqual(other.Conflicts)
        && Unrestorable.SequenceEqual(other.Unrestorable);

    public override bool Equals(object? obj) => Equals(obj as RestorePlan);
    public override int GetHashCode() => HashCode.Combine(Restores.Count, Conflicts.Count, Unrestorable.Count);

    public bool IsEmpty => Restores.Count == 0 && Conflicts.Count == 0 && Unrestorable.Count == 0;
  }

  public static RestorePlan RestorePlanFor(List<FileChange> dropped, Func<string, string?> read) {
    RestorePlan plan = new RestorePlan();
    List<string> order = new List<string>();
    Dictionary<string, List<FileChange>> byPath = new Dictionary<string, List<FileChange>>();
    foreach (FileChange c in dropped) {
      if (!byPath.ContainsKey(c.Path)) order.Add(c.Path);
      if (!byPath.TryGetValue(c.Path, out List<FileChange>? list)) {
        list = new List<FileChange>();
        byPath[c.Path] = list;
      }
      list.Add(c);
    }
    foreach (string path in order) {
      List<FileChange> changes = byPath[path];
      FileChange first = changes[0];
      FileChange last = changes[changes.Count - 1];
      if (read(path) != last.After) { plan.Conflicts.Add(path); continue; }
      if (first.Created == true) { plan.Restores.Add((path, RestorePlan.Action.Delete.Instance)); continue; }
      if (first.Restorable == false) { plan.Unrestorable.Add(path); continue; }
      plan.Restores.Add((path, new RestorePlan.Action.Write(first.Before)));
    }
    return plan;
  }

  private static readonly UTF8Encoding StrictUtf8 = new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

  public static string? ReadText(string path) {
    byte[] bytes;
    try { bytes = File.ReadAllBytes(path); } catch { return null; }
    try { return StrictUtf8.GetString(bytes); } catch { return null; }
  }

  public static List<string> Apply(RestorePlan plan) {
    List<string> failures = new List<string>();
    foreach ((string? path, RestorePlan.Action? action) in plan.Restores) {
      try {
        switch (action) {
          case RestorePlan.Action.Write w:
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, w.Text, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            File.Move(tmp, path, overwrite: true);
            break;
          case RestorePlan.Action.Delete:
            if (!File.Exists(path)) throw new FileNotFoundException("No such file or directory", path);
            File.Delete(path);
            break;
        }
      } catch (Exception e) {
        failures.Add(Path.GetFileName(path) + ": " + e.Message);
      }
    }
    return failures;
  }
}
