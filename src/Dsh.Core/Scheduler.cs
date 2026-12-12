using System.Text.Json;

namespace Dsh;

public sealed class Scheduler {
  public static readonly Scheduler Shared = new();

  private readonly object _lock = new();
  private List<AutomationTask> _tasks = new();
  public List<AutomationTask> Tasks { get { lock (_lock) return _tasks.ToList(); } }
  private void Mutate(Action<List<AutomationTask>> body) { lock (_lock) body(_tasks); }
  private T MutateRet<T>(Func<List<AutomationTask>, T> body) { lock (_lock) return body(_tasks); }
  private Timer? _timer;
  private readonly HashSet<Guid> _claimedIDs = new();
  private readonly SerialExecutor _io = new("dsh.sched");
  public event Action? OnChange;
  public Func<AutomationTask, Guid?>? RunTask;

  private Scheduler() {
    Load();
    _timer = new Timer(_ => Tick(), null, TimeSpan.FromSeconds(10), TimeSpan.FromSeconds(15));
  }

  private static string BackupFile => Settings.TasksFile + ".bak";

  private void Load() {
    List<AutomationTask>? decoded = null;
    try {
      if (File.Exists(Settings.TasksFile))
        decoded = JsonSerializer.Deserialize<List<AutomationTask>>(
            File.ReadAllText(Settings.TasksFile), DshJson.Options);
    } catch { }
    if (decoded == null) {
      try {
        if (File.Exists(BackupFile))
          decoded = JsonSerializer.Deserialize<List<AutomationTask>>(
              File.ReadAllText(BackupFile), DshJson.Options);
      } catch { }
    }
    if (decoded == null) return;
    DateTimeOffset now = DateTimeOffset.UtcNow;
    foreach (AutomationTask t in decoded) {
      foreach (TaskRun run in t.Runs) {
        if (run.Status == TaskRunStatus.Running) {
          run.Status = TaskRunStatus.Error;
          run.Message = "interrupted: app quit mid-run";
        }
      }
      if (t.NextFire == null) {
        t.NextFire = t.Schedule.NextFire();
        if (t.Schedule is Schedule.Once && t.NextFire == null) t.Enabled = false;
      } else if (t.Schedule is Schedule.Interval interval && interval.Seconds > 0) {
        DateTimeOffset next = t.NextFire.Value;
        if (next <= now) {
          int span = interval.Seconds;
          double steps = Math.Floor((now - next).TotalSeconds / span) + 1;
          next = next.AddSeconds(steps * span);
        }
        t.NextFire = next;
      }
    }
    lock (_lock) _tasks = decoded;
  }

  private void Persist() {
    _io.Enqueue(() => {
      List<AutomationTask> snapshot = Tasks;
      byte[] d;
      try { d = JsonSerializer.SerializeToUtf8Bytes(snapshot, DshJson.Options); } catch { return; }
      try {
        if (File.Exists(Settings.TasksFile)) {
          byte[] existing = File.ReadAllBytes(Settings.TasksFile);
          try {
            _ = JsonSerializer.Deserialize<List<AutomationTask>>(existing, DshJson.Options);
            DshIO.WriteAtomic(BackupFile, existing);
          } catch { }
        }
      } catch { }
      try { DshIO.WriteAtomic(Settings.TasksFile, d); } catch { }
    });
  }

  public AutomationTask Add(string title, string prompt, string workspace, Schedule schedule) {
    DateTimeOffset now = DateTimeOffset.UtcNow;
    DateTimeOffset? next = schedule.NextFire(now);
    if (!schedule.IsValidAt(now) || next == null)
      throw ToolError.Failed($"invalid schedule: {schedule.Summary}");
    AutomationTask t = new AutomationTask {
      Title = title,
      Prompt = prompt,
      Workspace = workspace,
      Schedule = schedule,
      NextFire = next,
    };
    Mutate(list => list.Add(t));
    Persist();
    OnChange?.Invoke();
    return t;
  }

  public void Flush() {
    TaskCompletionSource tcs = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    _io.Enqueue(() => tcs.TrySetResult());
    tcs.Task.Wait();
  }

  public bool Remove(Guid id) {
    bool removed = MutateRet(list => {
      int count = list.Count;
      list.RemoveAll(t => t.Id == id);
      return count != list.Count;
    });
    _ = MutateRet(list => { _claimedIDs.Remove(id); return 0; });
    if (!removed) return false;
    Persist();
    OnChange?.Invoke();
    return true;
  }

  public void SetEnabled(Guid id, bool on) {
    Mutate(list => {
      int i = list.FindIndex(t => t.Id == id);
      if (i >= 0) {
        DateTimeOffset? next = on ? list[i].Schedule.NextFire() : null;
        list[i].Enabled = on && next != null;
        list[i].NextFire = next;
      }
    });
    if (!on) _ = MutateRet(list => { _claimedIDs.Remove(id); return 0; });
    Persist();
    OnChange?.Invoke();
  }

  private void Tick() {
    DateTimeOffset now = DateTimeOffset.UtcNow;
    List<AutomationTask> due = MutateRet(list => {
      List<AutomationTask> outp = new List<AutomationTask>();
      foreach (AutomationTask t in list) {
        if (!t.Enabled || _claimedIDs.Contains(t.Id) || t.NextFire == null || t.NextFire > now) continue;
        _claimedIDs.Add(t.Id);
        outp.Add(t);
      }
      return outp;
    });
    foreach (AutomationTask? t in due) Task.Run(() => Fire(t));
    if (due.Count > 0) OnChange?.Invoke();
  }

  private bool IsClaimed(Guid id) {
    lock (_lock) return _claimedIDs.Contains(id);
  }

  private void Fire(AutomationTask task) {
    AutomationTask? current = Tasks.FirstOrDefault(t => t.Id == task.Id);
    if (current == null || !current.Enabled || !IsClaimed(task.Id)) return;
    if (current.Runs.LastOrDefault()?.Status == TaskRunStatus.Running) {
      Mutate(list => {
        int i = list.FindIndex(t => t.Id == task.Id);
        if (i >= 0) list[i].NextFire = list[i].Schedule.NextFire(DateTimeOffset.UtcNow);
      });
      _ = MutateRet(list => { _claimedIDs.Remove(task.Id); return 0; });
      Persist();
      OnChange?.Invoke();
      return;
    }
    Guid? sessionID = RunTask?.Invoke(current);
    if (sessionID == null) {
      Mutate(list => {
        int i = list.FindIndex(t => t.Id == task.Id);
        if (i >= 0) list[i].NextFire = DateTimeOffset.UtcNow.AddSeconds(300);
      });
      _ = MutateRet(list => { _claimedIDs.Remove(task.Id); return 0; });
      Persist();
      return;
    }
    Mutate(list => {
      int i = list.FindIndex(t => t.Id == task.Id);
      if (i >= 0) {
        if (list[i].Schedule is Schedule.Once) {
          list[i].Enabled = false;
          list[i].NextFire = null;
        } else {
          list[i].NextFire = list[i].Schedule.NextFire(DateTimeOffset.UtcNow);
        }
        list[i].Runs.Add(new TaskRun { SessionID = sessionID.Value, Status = TaskRunStatus.Running });
        if (list[i].Runs.Count > 50) list[i].Runs.RemoveRange(0, list[i].Runs.Count - 50);
      }
    });
    _ = MutateRet(list => { _claimedIDs.Remove(task.Id); return 0; });
    Persist();
    OnChange?.Invoke();
  }

  public void RecordResult(Guid taskID, Guid sessionID, string? error) {
    Mutate(list => {
      int i = list.FindIndex(t => t.Id == taskID);
      if (i < 0) return;
      for (int j = list[i].Runs.Count - 1; j >= 0; j--) {
        if (list[i].Runs[j].SessionID == sessionID) {
          list[i].Runs[j].Status = error == null ? TaskRunStatus.Ok : TaskRunStatus.Error;
          list[i].Runs[j].Message = error;
          break;
        }
      }
    });
    Persist();
    OnChange?.Invoke();
  }
}
