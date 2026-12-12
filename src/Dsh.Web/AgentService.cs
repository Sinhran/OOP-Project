using System.Collections.Concurrent;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Dsh;

namespace Dsh.Web;

public sealed class AgentService {
  public static readonly AgentService Shared = new();

  private readonly ConcurrentDictionary<Guid, Session> _live = new();
  private readonly ConcurrentDictionary<Guid, ActiveRun> _runs = new();
  private readonly ConcurrentDictionary<Guid, PendingApproval> _approvals = new();
  private readonly ConcurrentDictionary<Guid, List<Channel<JsonObject>>> _subscribers = new();
  private readonly ConcurrentDictionary<Guid, SemaphoreSlim> _runLocks = new();

  public sealed class ActiveRun {
    public required Guid SessionId { get; init; }
    public required AgentLoop Loop { get; init; }
    public required CancellationTokenSource Cts { get; init; }
    public DateTimeOffset Started { get; init; } = DateTimeOffset.UtcNow;
  }

  public sealed class PendingApproval {
    public required Guid Id { get; init; }
    public required Guid SessionId { get; init; }
    public required string Name { get; init; }
    public required string Summary { get; init; }
    public TaskCompletionSource<bool> Tcs { get; init; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
  }

  public Session GetSession(Guid id) {
    if (_live.TryGetValue(id, out Session? s)) return s;
    Session? stored = SessionStore.Shared.Load(id);
    if (stored != null) {
      s = stored;
      _live[id] = s;
      return s;
    }
    s = new Session { Title = "New session", Workspace = Settings.Shared.Workspace, Model = Settings.Shared.Model };
    s.SystemPromptInit();
    _live[id] = s;
    return s;
  }

  public void Adopt(Session s) { _live[s.Id] = s; SessionStore.Shared.Adopt(s); }

  public Session? FindSession(Guid id) {
    if (_live.TryGetValue(id, out Session? s)) return s;
    Session? stored = SessionStore.Shared.Load(id);
    if (stored != null) { _live[id] = stored; return stored; }
    return null;
  }


  public bool IsRunning(Guid sessionId) => _runs.ContainsKey(sessionId);

  public PendingApproval? GetApproval(Guid id) => _approvals.TryGetValue(id, out PendingApproval? a) ? a : null;

  public bool ResolveApproval(Guid id, bool allow) {
    if (_approvals.TryRemove(id, out PendingApproval? a)) {
      a.Tcs.TrySetResult(allow);
      return true;
    }
    return false;
  }

  public void DenyAll(Guid sessionId) {
    foreach (KeyValuePair<Guid, PendingApproval> kv in _approvals)
      if (kv.Value.SessionId == sessionId && _approvals.TryRemove(kv.Key, out PendingApproval? a))
        a.Tcs.TrySetResult(false);
  }

  public Channel<JsonObject> Subscribe(Guid sessionId) {
    Channel<JsonObject> ch = Channel.CreateUnbounded<JsonObject>(new UnboundedChannelOptions { SingleReader = false });
    _subscribers.AddOrUpdate(sessionId,
        _ => new List<Channel<JsonObject>> { ch },
        (_, list) => { lock (list) list.Add(ch); return list; });
    return ch;
  }

  public void Unsubscribe(Guid sessionId, Channel<JsonObject> ch) {
    if (_subscribers.TryGetValue(sessionId, out List<Channel<JsonObject>>? list)) {
      lock (list) list.Remove(ch);
      ch.Writer.TryComplete();
    }
  }

  public void Broadcast(Guid sessionId, JsonObject evt) {
    if (_subscribers.TryGetValue(sessionId, out List<Channel<JsonObject>>? list))
      lock (list)
        foreach (Channel<JsonObject> ch in list)
          ch.Writer.TryWrite(evt);
  }

  public void BroadcastAll(JsonObject evt) {
    foreach (KeyValuePair<Guid, List<Channel<JsonObject>>> kv in _subscribers)
      Broadcast(kv.Key, evt);
  }

  public bool StartRun(Guid sessionId, string userText, List<Attachment>? attachments, string? wireContent) {
    SemaphoreSlim gate = _runLocks.GetOrAdd(sessionId, _ => new SemaphoreSlim(1, 1));
    if (!gate.Wait(0)) return false;
    try {
      if (_runs.ContainsKey(sessionId)) return false;
      Session session = GetSession(sessionId);
      session.Running = true;

      AgentLoop loop = new AgentLoop();
      Config cfg = new Config {
        BaseURL = Settings.Shared.BaseURL,
        ApiKey = Settings.Shared.ApiKey,
        Model = ModelCatalog.PreferredModel(ModelCatalog.Shared.Models, Settings.Shared.Model, session.Model),
      };
      loop.Client = new DeepSeekClient { Config = cfg };
      loop.OnEvent = e => HandleEvent(sessionId, e);
      loop.Approve = (name, summary) => RequestApproval(sessionId, name, summary);
      CancellationTokenSource cts = new CancellationTokenSource();

      ActiveRun run = new ActiveRun { SessionId = sessionId, Loop = loop, Cts = cts };
      _runs[sessionId] = run;

      _ = Task.Run(async () => {
        Session result = session;
        try {
          result = await loop.Run(session, userText, attachments, wireContent);
        } catch (Exception ex) {
          Broadcast(sessionId, Ev("failed", ("message", ex.Message)));
        } finally {
          _runs.TryRemove(sessionId, out _);
          DenyAll(sessionId);
          result.Running = false;
          _live[sessionId] = result;
          if (SessionStore.Shared.Sessions.Any(s => s.Id == sessionId))
            SessionStore.Shared.Save(result);
          else
            SessionStore.Shared.Adopt(result);
          Broadcast(sessionId, Ev("run-ended", ("sessionId", sessionId.ToString("D").ToUpperInvariant())));
          gate.Release();
        }
      });
      return true;
    } catch {
      gate.Release();
      throw;
    }
  }

  public void StartAutomation(Session session, string prompt) {
    Adopt(session);
    AgentLoop loop = new AgentLoop {
      AutonomyCap = Autonomy.AutoWrite,
      Approve = (_, _) => Task.FromResult(false),
    };
    loop.Client = new DeepSeekClient {
      Config = new Config {
        BaseURL = Settings.Shared.BaseURL,
        ApiKey = Settings.Shared.ApiKey,
        Model = ModelCatalog.PreferredModel(ModelCatalog.Shared.Models, Settings.Shared.Model, session.Model),
      },
    };
    loop.OnEvent = e => HandleEvent(session.Id, e);
    _ = Task.Run(async () => {
      string? error = null;
      try {
        Session result = await loop.Run(session, prompt);
        result.Running = false;
        SessionStore.Shared.Touch(result);
      } catch (Exception ex) { error = ex.Message; }
      if (session.ScheduledTaskID is { } taskId)
        Scheduler.Shared.RecordResult(taskId, session.Id, error);
    });
  }

  public bool Cancel(Guid sessionId) {
    if (_runs.TryGetValue(sessionId, out ActiveRun? run)) {
      run.Loop.Cancel();
      DenyAll(sessionId);
      return true;
    }
    return false;
  }

  private async Task<bool> RequestApproval(Guid sessionId, string name, string summary) {
    Guid id = Guid.NewGuid();
    PendingApproval pending = new PendingApproval { Id = id, SessionId = sessionId, Name = name, Summary = summary };
    _approvals[id] = pending;
    Broadcast(sessionId, Ev("approval", ("id", id.ToString("D").ToUpperInvariant()), ("name", name), ("summary", summary)));
    try {
      return await pending.Tcs.Task;
    } finally {
      _approvals.TryRemove(id, out _);
    }
  }

  private void HandleEvent(Guid sessionId, AgentEvent e) {
    Session session = GetSession(sessionId);
    switch (e) {
      case AgentEvent.User m: Broadcast(sessionId, Ev("user", ("message", MessageJson(m.Message)))); break;
      case AgentEvent.AssistantStart a: Broadcast(sessionId, Ev("assistant-start", ("id", a.MessageId.ToString("D").ToUpperInvariant()))); break;
      case AgentEvent.Text t: Broadcast(sessionId, Ev("text", ("id", t.MessageId.ToString("D").ToUpperInvariant()), ("delta", t.Content))); break;
      case AgentEvent.Reasoning r: Broadcast(sessionId, Ev("reasoning", ("id", r.MessageId.ToString("D").ToUpperInvariant()), ("delta", r.Content))); break;
      case AgentEvent.DiscardAssistant d: Broadcast(sessionId, Ev("discard", ("id", d.MessageId.ToString("D").ToUpperInvariant()))); break;
      case AgentEvent.StepStart s: Broadcast(sessionId, Ev("step-start", ("id", s.MessageId.ToString("D").ToUpperInvariant()), ("step", StepJson(s.Step)))); break;
      case AgentEvent.StepFinish s: Broadcast(sessionId, Ev("step-finish", ("id", s.MessageId.ToString("D").ToUpperInvariant()), ("step", StepJson(s.Step)))); break;
      case AgentEvent.Status st: Broadcast(sessionId, Ev("status", ("message", st.Message))); break;
      case AgentEvent.Change c:
        Broadcast(sessionId, Ev("change", ("change", ChangeJson(c.Value))));
        Broadcast(sessionId, Ev("review-badge", ("count", session.Changes.Count)));
        break;
      case AgentEvent.Done: Broadcast(sessionId, Ev("done")); break;
      case AgentEvent.Failed f: Broadcast(sessionId, Ev("failed", ("message", f.Message))); break;
    }
  }

  public static JsonObject Ev(string type, params (string Key, object? Value)[] fields) {
    JsonObject o = new JsonObject { ["type"] = type };
    foreach ((string? k, object? v) in fields)
      o[k] = v switch {
        null => null,
        JsonNode n => n,
        string s => s,
        bool b => b,
        int i => i,
        Guid g => g.ToString("D").ToUpperInvariant(),
        DateTimeOffset d => d,
        _ => JsonValue.Create(v),
      };
    return o;
  }

  public static JsonObject MessageJson(Message m) => new() {
    ["id"] = m.Id.ToString("D").ToUpperInvariant(),
    ["role"] = m.Role.ToString().ToLowerInvariant(),
    ["content"] = m.Content,
    ["reasoning"] = m.Reasoning,
    ["turn"] = m.Turn,
    ["time"] = m.Time,
    ["steps"] = new JsonArray(m.Steps.Select(StepJson).Cast<JsonNode?>().ToArray()),
  };

  public static JsonObject StepJson(Step s) => new() {
    ["id"] = s.Id.ToString("D").ToUpperInvariant(),
    ["kind"] = s.Kind.ToString().ToLowerInvariant(),
    ["name"] = s.Name,
    ["payload"] = s.Payload,
    ["result"] = s.Result,
    ["status"] = s.Status.ToString().ToLowerInvariant(),
    ["durationMS"] = s.DurationMS,
    ["expanded"] = s.Expanded,
  };

  public static JsonObject ChangeJson(FileChange c) => new() {
    ["id"] = c.Id.ToString("D").ToUpperInvariant(),
    ["path"] = c.Path,
    ["before"] = c.Before,
    ["after"] = c.After,
    ["turn"] = c.Turn,
    ["time"] = c.Time,
    ["created"] = c.Created,
    ["restorable"] = c.Restorable,
  };

  public static JsonObject SessionJson(Session s, bool includeWire = false) => new() {
    ["id"] = s.Id.ToString("D").ToUpperInvariant(),
    ["title"] = s.Title,
    ["created"] = s.Created,
    ["updated"] = s.Updated,
    ["workspace"] = s.Workspace,
    ["model"] = s.Model,
    ["running"] = s.Running,
    ["scheduledTaskID"] = s.ScheduledTaskID?.ToString("D").ToUpperInvariant(),
    ["messages"] = new JsonArray(s.Messages.Select(MessageJson).Cast<JsonNode?>().ToArray()),
    ["changes"] = new JsonArray(s.Changes.Select(ChangeJson).Cast<JsonNode?>().ToArray()),
    ["wire"] = includeWire ? new JsonArray(s.Wire.Select(w => Json.Parse(Json.Compact(w)) ?? new JsonObject()).ToArray()) : null,
  };

  public static string Serialize(JsonObject o) => Json.Compact(o);
}
