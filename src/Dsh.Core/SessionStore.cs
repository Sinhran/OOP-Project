using System.Text.Json;
using Microsoft.Data.Sqlite;

namespace Dsh;

public interface ISessionStore {
  Session[] Sessions { get; }
  IReadOnlyDictionary<Guid, string> Undecryptable { get; }
  Session? Load(Guid id);
  void Save(Session s);
  void Flush();
  Session NewSession(string workspace);
  void Adopt(Session s);
  void Delete(Guid id);
  void Touch(Session s);
  Session[] Search(string? query);
  bool Rename(Guid id, string title);
}

public sealed class SessionStore : ISessionStore {
  public static readonly SessionStore Shared = new();

  private readonly System.Collections.Concurrent.BlockingCollection<Action> _ioQueue = new();
  private readonly Thread _ioThread;

  private Dictionary<Guid, Session> _pending = new();
  private bool _saveScheduled;
  private int _flushFailures;

  private List<Session> _sessions = new();
  private readonly object _sessionsLock = new();

  public Session[] Sessions {
    get { lock (_sessionsLock) return _sessions.ToArray(); }
  }

  public IReadOnlyDictionary<Guid, string> Undecryptable { get; } = new Dictionary<Guid, string>();

  private SessionStore() {
    _ioThread = new Thread(IoLoop) { IsBackground = true, Name = "dsh.store.io" };
    _ioThread.Start();
    if (!Preview.Enabled && !Settings.IsTestRun) {
      EnsureSchema();
      LoadAll();
    }
  }

  private void UpdateSessions(Action<List<Session>> body) {
    lock (_sessionsLock) body(_sessions);
  }

  private T UpdateSessionsRet<T>(Func<List<Session>, T> body) {
    lock (_sessionsLock) return body(_sessions);
  }

  private static string Fmt(Guid id) => id.ToString("D").ToUpperInvariant();
  private static void Report(string msg) => Console.Error.WriteLine("SessionStore: " + msg);

  private SqliteConnection OpenConnection() {
    Directory.CreateDirectory(Settings.SupportDir);
    string path = Path.Combine(Settings.SupportDir, "sessions.db");
    SqliteConnection conn = new SqliteConnection($"Data Source={path};Foreign Keys=True");
    conn.Open();
    return conn;
  }

  private void EnsureSchema() {
    try {
      using SqliteConnection conn = OpenConnection();
      using SqliteCommand cmd = conn.CreateCommand();
      cmd.CommandText = """
                CREATE TABLE IF NOT EXISTS sessions (
                    id                TEXT NOT NULL PRIMARY KEY,
                    title             TEXT NOT NULL,
                    created           TEXT NOT NULL,
                    updated           TEXT NOT NULL,
                    workspace         TEXT NOT NULL,
                    model             TEXT NOT NULL,
                    scheduled_task_id TEXT NULL
                );

                CREATE TABLE IF NOT EXISTS messages (
                    id         TEXT    NOT NULL PRIMARY KEY,
                    session_id TEXT    NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
                    sort_order INTEGER NOT NULL,
                    role       INTEGER NOT NULL,
                    content    TEXT    NOT NULL,
                    reasoning  TEXT    NOT NULL,
                    time       TEXT    NOT NULL,
                    turn       INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS ix_messages_session_id ON messages(session_id, sort_order);

                CREATE TABLE IF NOT EXISTS steps (
                    id          TEXT    NOT NULL PRIMARY KEY,
                    message_id  TEXT    NOT NULL REFERENCES messages(id) ON DELETE CASCADE,
                    sort_order  INTEGER NOT NULL,
                    kind        INTEGER NOT NULL,
                    name        TEXT    NOT NULL,
                    payload     TEXT    NOT NULL,
                    result      TEXT    NOT NULL,
                    status      INTEGER NOT NULL,
                    duration_ms INTEGER NOT NULL,
                    expanded    INTEGER NOT NULL
                );
                CREATE INDEX IF NOT EXISTS ix_steps_message_id ON steps(message_id, sort_order);

                CREATE TABLE IF NOT EXISTS wire_messages (
                    id                INTEGER PRIMARY KEY AUTOINCREMENT,
                    session_id        TEXT    NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
                    sort_order        INTEGER NOT NULL,
                    role              INTEGER NOT NULL,
                    content           TEXT    NULL,
                    reasoning_content TEXT    NULL,
                    tool_call_id      TEXT    NULL,
                    name              TEXT    NULL
                );
                CREATE INDEX IF NOT EXISTS ix_wire_messages_session_id ON wire_messages(session_id, sort_order);

                CREATE TABLE IF NOT EXISTS wire_tool_calls (
                    row_id             INTEGER PRIMARY KEY AUTOINCREMENT,
                    wire_message_id    INTEGER NOT NULL REFERENCES wire_messages(id) ON DELETE CASCADE,
                    sort_order         INTEGER NOT NULL,
                    call_id            TEXT    NOT NULL,
                    type               TEXT    NOT NULL,
                    function_name      TEXT    NOT NULL,
                    function_arguments TEXT    NOT NULL
                );
                CREATE INDEX IF NOT EXISTS ix_wire_tool_calls_msg_id ON wire_tool_calls(wire_message_id, sort_order);

                CREATE TABLE IF NOT EXISTS file_changes (
                    id          TEXT    NOT NULL PRIMARY KEY,
                    session_id  TEXT    NOT NULL REFERENCES sessions(id) ON DELETE CASCADE,
                    sort_order  INTEGER NOT NULL,
                    path        TEXT    NOT NULL,
                    before_text TEXT    NOT NULL,
                    after_text  TEXT    NOT NULL,
                    turn        INTEGER NOT NULL,
                    time        TEXT    NOT NULL,
                    created     INTEGER NULL,
                    restorable  INTEGER NULL
                );
                CREATE INDEX IF NOT EXISTS ix_file_changes_session_id ON file_changes(session_id, sort_order);
                """;
      cmd.ExecuteNonQuery();
    } catch (Exception e) {
      Report($"schema init failed: {e.Message}");
    }
  }

  private void IoLoop() {
    foreach (Action body in _ioQueue.GetConsumingEnumerable()) {
      try { body(); } catch (Exception e) { Report($"io error: {e.Message}"); }
    }
  }

  private void EnqueueIo(Action body) => _ioQueue.Add(body);

  private void LoadAll() {
    List<Guid> ids = new List<Guid>();
    try {
      using SqliteConnection conn = OpenConnection();
      using SqliteCommand cmd = conn.CreateCommand();
      cmd.CommandText = "SELECT id FROM sessions ORDER BY updated DESC;";
      using SqliteDataReader reader = cmd.ExecuteReader();
      while (reader.Read())
        ids.Add(reader.GetGuid(0));
    } catch (Exception e) {
      Report($"load index failed: {e.Message}");
    }

    List<Session> loaded = new List<Session>();
    foreach (Guid id in ids) {
      if (Load(id) is { } s) loaded.Add(s);
    }
    _sessions = loaded.OrderByDescending(s => s.Updated).ToList();
  }

  public Session? Load(Guid id) {
    try {
      using SqliteConnection conn = OpenConnection();

      Session? session = null;
      using (SqliteCommand cmd = conn.CreateCommand()) {
        cmd.CommandText = """
                    SELECT id, title, created, updated, workspace, model, scheduled_task_id
                    FROM sessions
                    WHERE id = @id;
                    """;
        cmd.Parameters.AddWithValue("@id", id);
        using SqliteDataReader r = cmd.ExecuteReader();
        if (!r.Read()) return null;

        session = new Session {
          Id = r.GetGuid(0),
          Title = r.GetString(1),
          Created = r.GetDateTimeOffset(2),
          Updated = r.GetDateTimeOffset(3),
          Workspace = r.GetString(4),
          Model = r.GetString(5),
          ScheduledTaskID = r.IsDBNull(6) ? null : r.GetGuid(6),
        };
      }

      Dictionary<Guid, Message> messageById = new Dictionary<Guid, Message>();
      using (SqliteCommand cmd = conn.CreateCommand()) {
        cmd.CommandText = """
                    SELECT id, role, content, reasoning, [time], turn
                    FROM messages
                    WHERE session_id = @sid
                    ORDER BY sort_order ASC;
                    """;
        cmd.Parameters.AddWithValue("@sid", id);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) {
          Message m = new Message {
            Id = r.GetGuid(0),
            Role = (Role)r.GetInt32(1),
            Content = r.GetString(2),
            Reasoning = r.GetString(3),
            Time = r.GetDateTimeOffset(4),
            Turn = r.GetInt32(5),
          };
          session.Messages.Add(m);
          messageById[m.Id] = m;
        }
      }

      using (SqliteCommand cmd = conn.CreateCommand()) {
        cmd.CommandText = """
                    SELECT s.id, s.message_id, s.kind, s.name, s.payload, s.result, s.status, s.duration_ms, s.expanded
                    FROM steps s
                    INNER JOIN messages m ON m.id = s.message_id
                    WHERE m.session_id = @sid
                    ORDER BY s.sort_order ASC;
                    """;
        cmd.Parameters.AddWithValue("@sid", id);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) {
          Guid mid = r.GetGuid(1);
          if (!messageById.TryGetValue(mid, out Message? msg)) continue;
          msg.Steps.Add(new Step {
            Id = r.GetGuid(0),
            Kind = (StepKind)r.GetInt32(2),
            Name = r.GetString(3),
            Payload = r.GetString(4),
            Result = r.GetString(5),
            Status = (StepStatus)r.GetInt32(6),
            DurationMS = r.GetInt32(7),
            Expanded = r.GetBoolean(8),
          });
        }
      }

      Dictionary<long, WireMessage> wireByRowId = new Dictionary<long, WireMessage>();
      using (SqliteCommand cmd = conn.CreateCommand()) {
        cmd.CommandText = """
                    SELECT id, role, content, reasoning_content, tool_call_id, name
                    FROM wire_messages
                    WHERE session_id = @sid
                    ORDER BY sort_order ASC;
                    """;
        cmd.Parameters.AddWithValue("@sid", id);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) {
          long rowId = r.GetInt64(0);
          WireMessage wm = new WireMessage {
            Role = (Role)r.GetInt32(1),
            Content = r.IsDBNull(2) ? null : r.GetString(2),
            ReasoningContent = r.IsDBNull(3) ? null : r.GetString(3),
            ToolCallId = r.IsDBNull(4) ? null : r.GetString(4),
            Name = r.IsDBNull(5) ? null : r.GetString(5),
          };
          session.Wire.Add(wm);
          wireByRowId[rowId] = wm;
        }
      }

      using (SqliteCommand cmd = conn.CreateCommand()) {
        cmd.CommandText = """
                    SELECT tc.wire_message_id, tc.call_id, tc.[type], tc.function_name, tc.function_arguments
                    FROM wire_tool_calls tc
                    INNER JOIN wire_messages wm ON wm.id = tc.wire_message_id
                    WHERE wm.session_id = @sid
                    ORDER BY tc.sort_order ASC;
                    """;
        cmd.Parameters.AddWithValue("@sid", id);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) {
          long wmId = r.GetInt64(0);
          if (!wireByRowId.TryGetValue(wmId, out WireMessage? wm)) continue;
          wm.ToolCalls ??= new List<WireToolCall>();
          wm.ToolCalls.Add(new WireToolCall {
            Id = r.GetString(1),
            Type = r.GetString(2),
            Function = new WireToolCall.WireFunction {
              Name = r.GetString(3),
              Arguments = r.GetString(4),
            },
          });
        }
      }

      using (SqliteCommand cmd = conn.CreateCommand()) {
        cmd.CommandText = """
                    SELECT id, path, before_text, after_text, turn, [time], created, restorable
                    FROM file_changes
                    WHERE session_id = @sid
                    ORDER BY sort_order ASC;
                    """;
        cmd.Parameters.AddWithValue("@sid", id);
        using SqliteDataReader r = cmd.ExecuteReader();
        while (r.Read()) {
          session.Changes.Add(new FileChange {
            Id = r.GetGuid(0),
            Path = r.GetString(1),
            Before = r.GetString(2),
            After = r.GetString(3),
            Turn = r.GetInt32(4),
            Time = r.GetDateTimeOffset(5),
            Created = r.IsDBNull(6) ? null : r.GetBoolean(6),
            Restorable = r.IsDBNull(7) ? null : r.GetBoolean(7),
          });
        }
      }

      return session;
    } catch (Exception e) {
      Report($"load session {Fmt(id)} failed: {e.Message}");
      return null;
    }
  }

  public void Save(Session s) {
    bool tracked = UpdateSessionsRet(list => list.Any(x => x.Id == s.Id));
    if (!tracked) return;
    Session copy = CloneSession(s);
    copy.Running = false;
    Guid id = s.Id;
    EnqueueIo(() => {
      _pending[id] = copy;
      ScheduleFlushLocked();
    });
  }

  private void ScheduleFlushLocked() {
    if (_saveScheduled) return;
    _saveScheduled = true;
    _ = Task.Run(async () => {
      await Task.Delay(TimeSpan.FromSeconds(0.5)).ConfigureAwait(false);
      EnqueueIo(FlushPending);
    });
  }

  private void FlushPending() {
    _saveScheduled = false;
    if (_pending.Count == 0) return;
    if (Preview.Enabled || Settings.IsTestRun) { _pending.Clear(); return; }

    Dictionary<Guid, Session> batch = _pending;
    _pending = new Dictionary<Guid, Session>();
    Dictionary<Guid, Session> failed = new Dictionary<Guid, Session>();

    try {
      using SqliteConnection conn = OpenConnection();
      foreach ((Guid id, Session? s) in batch) {
        try {
          using SqliteTransaction tx = conn.BeginTransaction();
          UpsertSession(conn, tx, s);
          tx.Commit();
        } catch (Exception e) {
          failed[id] = s;
          Report($"session {Fmt(id)} save failed: {e.Message}");
        }
      }
    } catch (Exception e) {
      foreach ((Guid id, Session? s) in batch) failed[id] = s;
      Report($"sql connection failed: {e.Message}");
    }

    if (failed.Count > 0) {
      foreach ((Guid id, Session? s) in failed) _pending[id] = s;
      _flushFailures++;
      if (_flushFailures <= 3)
        ScheduleFlushLocked();
      else
        Report($"session writes still failing after {_flushFailures} attempts; retrying on next save");
      return;
    }

    _flushFailures = 0;
  }

  private static void UpsertSession(SqliteConnection conn, SqliteTransaction tx, Session s) {
    using (SqliteCommand cmd = conn.CreateCommand()) {
      cmd.Transaction = tx;
      cmd.CommandText = """
                INSERT INTO sessions (id, title, created, updated, workspace, model, scheduled_task_id)
                VALUES (@id, @title, @created, @updated, @workspace, @model, @task)
                ON CONFLICT(id) DO UPDATE SET
                    title = @title, created = @created, updated = @updated,
                    workspace = @workspace, model = @model, scheduled_task_id = @task;
                """;
      cmd.Parameters.AddWithValue("@id", s.Id);
      cmd.Parameters.AddWithValue("@title", s.Title);
      cmd.Parameters.AddWithValue("@created", s.Created);
      cmd.Parameters.AddWithValue("@updated", s.Updated);
      cmd.Parameters.AddWithValue("@workspace", s.Workspace);
      cmd.Parameters.AddWithValue("@model", s.Model);
      cmd.Parameters.AddWithValue("@task", s.ScheduledTaskID.HasValue ? s.ScheduledTaskID.Value : DBNull.Value);
      cmd.ExecuteNonQuery();
    }

    foreach (string? table in new[] { "messages", "wire_messages", "file_changes" }) {
      using SqliteCommand del = conn.CreateCommand();
      del.Transaction = tx;
      del.CommandText = $"DELETE FROM {table} WHERE session_id = @sid;";
      del.Parameters.AddWithValue("@sid", s.Id);
      del.ExecuteNonQuery();
    }

    for (int mi = 0; mi < s.Messages.Count; mi++) {
      Message m = s.Messages[mi];
      using (SqliteCommand cmd = conn.CreateCommand()) {
        cmd.Transaction = tx;
        cmd.CommandText = """
                    INSERT INTO messages (id, session_id, sort_order, role, content, reasoning, [time], turn)
                    VALUES (@id, @sid, @ord, @role, @content, @reasoning, @time, @turn);
                    """;
        cmd.Parameters.AddWithValue("@id", m.Id);
        cmd.Parameters.AddWithValue("@sid", s.Id);
        cmd.Parameters.AddWithValue("@ord", mi);
        cmd.Parameters.AddWithValue("@role", (int)m.Role);
        cmd.Parameters.AddWithValue("@content", m.Content);
        cmd.Parameters.AddWithValue("@reasoning", m.Reasoning);
        cmd.Parameters.AddWithValue("@time", m.Time);
        cmd.Parameters.AddWithValue("@turn", m.Turn);
        cmd.ExecuteNonQuery();
      }

      for (int si = 0; si < m.Steps.Count; si++) {
        Step st = m.Steps[si];
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
                    INSERT INTO steps (id, message_id, sort_order, kind, name, payload, result, status, duration_ms, expanded)
                    VALUES (@id, @mid, @ord, @kind, @name, @payload, @result, @status, @dur, @exp);
                    """;
        cmd.Parameters.AddWithValue("@id", st.Id);
        cmd.Parameters.AddWithValue("@mid", m.Id);
        cmd.Parameters.AddWithValue("@ord", si);
        cmd.Parameters.AddWithValue("@kind", (int)st.Kind);
        cmd.Parameters.AddWithValue("@name", st.Name);
        cmd.Parameters.AddWithValue("@payload", st.Payload);
        cmd.Parameters.AddWithValue("@result", st.Result);
        cmd.Parameters.AddWithValue("@status", (int)st.Status);
        cmd.Parameters.AddWithValue("@dur", st.DurationMS);
        cmd.Parameters.AddWithValue("@exp", st.Expanded);
        cmd.ExecuteNonQuery();
      }
    }

    for (int wi = 0; wi < s.Wire.Count; wi++) {
      WireMessage wm = s.Wire[wi];
      long wmRowId;
      using (SqliteCommand cmd = conn.CreateCommand()) {
        cmd.Transaction = tx;
        cmd.CommandText = """
                    INSERT INTO wire_messages (session_id, sort_order, role, content, reasoning_content, tool_call_id, name)
                    VALUES (@sid, @ord, @role, @content, @rc, @tcid, @name)
                    RETURNING id;
                    """;
        cmd.Parameters.AddWithValue("@sid", s.Id);
        cmd.Parameters.AddWithValue("@ord", wi);
        cmd.Parameters.AddWithValue("@role", (int)wm.Role);
        cmd.Parameters.AddWithValue("@content", (object?)wm.Content ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@rc", (object?)wm.ReasoningContent ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@tcid", (object?)wm.ToolCallId ?? DBNull.Value);
        cmd.Parameters.AddWithValue("@name", (object?)wm.Name ?? DBNull.Value);
        wmRowId = (long)cmd.ExecuteScalar()!;
      }

      if (wm.ToolCalls == null) continue;
      for (int ti = 0; ti < wm.ToolCalls.Count; ti++) {
        WireToolCall tc = wm.ToolCalls[ti];
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.Transaction = tx;
        cmd.CommandText = """
                    INSERT INTO wire_tool_calls (wire_message_id, sort_order, call_id, [type], function_name, function_arguments)
                    VALUES (@wmid, @ord, @cid, @type, @fname, @fargs);
                    """;
        cmd.Parameters.AddWithValue("@wmid", wmRowId);
        cmd.Parameters.AddWithValue("@ord", ti);
        cmd.Parameters.AddWithValue("@cid", tc.Id);
        cmd.Parameters.AddWithValue("@type", tc.Type);
        cmd.Parameters.AddWithValue("@fname", tc.Function.Name);
        cmd.Parameters.AddWithValue("@fargs", tc.Function.Arguments);
        cmd.ExecuteNonQuery();
      }
    }

    for (int ci = 0; ci < s.Changes.Count; ci++) {
      FileChange fc = s.Changes[ci];
      using SqliteCommand cmd = conn.CreateCommand();
      cmd.Transaction = tx;
      cmd.CommandText = """
                INSERT INTO file_changes (id, session_id, sort_order, path, before_text, after_text, turn, [time], created, restorable)
                VALUES (@id, @sid, @ord, @path, @before, @after, @turn, @time, @created, @restorable);
                """;
      cmd.Parameters.AddWithValue("@id", fc.Id);
      cmd.Parameters.AddWithValue("@sid", s.Id);
      cmd.Parameters.AddWithValue("@ord", ci);
      cmd.Parameters.AddWithValue("@path", fc.Path);
      cmd.Parameters.AddWithValue("@before", fc.Before);
      cmd.Parameters.AddWithValue("@after", fc.After);
      cmd.Parameters.AddWithValue("@turn", fc.Turn);
      cmd.Parameters.AddWithValue("@time", fc.Time);
      cmd.Parameters.AddWithValue("@created", fc.Created.HasValue ? fc.Created.Value : DBNull.Value);
      cmd.Parameters.AddWithValue("@restorable", fc.Restorable.HasValue ? fc.Restorable.Value : DBNull.Value);
      cmd.ExecuteNonQuery();
    }
  }

  public void Flush() {
    ManualResetEventSlim done = new ManualResetEventSlim(false);
    EnqueueIo(() => { try { FlushPending(); } finally { done.Set(); } });
    done.Wait();
  }

  public Session NewSession(string workspace) {
    Session s = new Session { Title = "New session", Workspace = workspace, Model = Settings.Shared.Model };
    s.SystemPromptInit();
    UpdateSessions(list => list.Insert(0, s));
    Save(s);
    return s;
  }

  public void Adopt(Session s) {
    UpdateSessions(list => {
      if (!list.Any(x => x.Id == s.Id))
        list.Insert(0, s);
    });
    Save(s);
  }

  public void Delete(Guid id) {
    UpdateSessions(list => list.RemoveAll(x => x.Id == id));
    EnqueueIo(() => {
      _pending.Remove(id);
      if (Preview.Enabled || Settings.IsTestRun) return;
      try {
        using SqliteConnection conn = OpenConnection();
        using SqliteCommand cmd = conn.CreateCommand();
        cmd.CommandText = "DELETE FROM sessions WHERE id = @id;";
        cmd.Parameters.AddWithValue("@id", id);
        cmd.ExecuteNonQuery();
      } catch (Exception e) {
        Report($"session delete failed: {e.Message}");
      }
    });
  }

  public void Touch(Session s) {
    UpdateSessions(list => {
      int i = list.FindIndex(x => x.Id == s.Id);
      if (i >= 0) {
        list[i] = s;
        list.Sort((a, b) => b.Updated.CompareTo(a.Updated));
      }
    });
    Save(s);
  }

  public Session[] Search(string? query) {
    if (string.IsNullOrWhiteSpace(query)) return Sessions;
    string q = query.Trim();
    return Sessions.Where(s =>
        s.Title.Contains(q, StringComparison.OrdinalIgnoreCase)
        || s.Workspace.Contains(q, StringComparison.OrdinalIgnoreCase)
        || s.Model.Contains(q, StringComparison.OrdinalIgnoreCase)
        || s.Updated.ToString("yyyy-MM-dd").Contains(q, StringComparison.OrdinalIgnoreCase)
        || s.Created.ToString("yyyy-MM-dd").Contains(q, StringComparison.OrdinalIgnoreCase)
    ).ToArray();
  }

  public bool Rename(Guid id, string title) {
    string trimmed = title.Trim();
    if (string.IsNullOrEmpty(trimmed)) return false;

    Session? target = null;
    UpdateSessions(list => {
      target = list.FirstOrDefault(x => x.Id == id);
      if (target != null) {
        target.Title = trimmed;
        target.Updated = DateTimeOffset.UtcNow;
        list.Sort((a, b) => b.Updated.CompareTo(a.Updated));
      }
    });
    if (target == null) return false;
    Save(target);
    return true;
  }

  internal static Session CloneSession(Session s)
      => JsonSerializer.Deserialize<Session>(JsonSerializer.Serialize(s, DshJson.Options), DshJson.Options)!;
}
