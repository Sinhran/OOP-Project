using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Dsh;

public abstract record AgentEvent {
  public sealed record User(Message Message) : AgentEvent;
  public sealed record AssistantStart(Guid MessageId) : AgentEvent;
  public sealed record Text(Guid MessageId, string Content) : AgentEvent;
  public sealed record Reasoning(Guid MessageId, string Content) : AgentEvent;
  public sealed record DiscardAssistant(Guid MessageId) : AgentEvent;
  public sealed record StepStart(Guid MessageId, Step Step) : AgentEvent;
  public sealed record StepFinish(Guid MessageId, Step Step) : AgentEvent;
  public sealed record Status(string Message) : AgentEvent;
  public sealed record Change(FileChange Value) : AgentEvent;
  public sealed record Done() : AgentEvent;
  public sealed record Failed(string Message) : AgentEvent;
}

public sealed class AgentLoop {
  private sealed class ChangeRecorder {
    private readonly object _lock = new();
    private int _turn;
    private List<FileChange> _changes = new();
    private readonly Action<FileChange> _onChange;

    public ChangeRecorder(Action<FileChange> onChange) { _onChange = onChange; }

    public void SetTurn(int turn) { lock (_lock) _turn = turn; }

    public void Record(FileChange change) {
      lock (_lock) {
        change.Turn = _turn;
        _changes.Add(change);
      }
      _onChange(change);
    }

    public List<FileChange> Take() {
      lock (_lock) {
        List<FileChange> result = _changes;
        _changes = new List<FileChange>();
        return result;
      }
    }
  }

  public DeepSeekClient Client { get; set; } = new();
  public Action<AgentEvent> OnEvent { get; set; } = _ => { };
  public Func<string, string, Task<bool>> Approve { get; set; } = (_, _) => Task.FromResult(false);
  public HashSet<string>? AllowedTools { get; set; } = null;
  public Autonomy? AutonomyCap { get; set; } = null;
  private Autonomy Autonomy => Settings.Shared.Autonomy.CappedAt(AutonomyCap);

  private readonly object _cancelLock = new();
  private bool _cancelFlag;
  private CancellationTokenSource _cts = new();

  private bool Cancelled {
    get { lock (_cancelLock) return _cancelFlag || _cts.IsCancellationRequested; }
  }

  public void Cancel() {
    lock (_cancelLock) {
      _cancelFlag = true;
      try { _cts.Cancel(); } catch (ObjectDisposedException) { }
    }
  }

  private CancellationToken ResetCancellation() {
    lock (_cancelLock) {
      _cancelFlag = false;
      try { _cts.Cancel(); } catch { }
      _cts.Dispose();
      _cts = new CancellationTokenSource();
      return _cts.Token;
    }
  }

  public ToolContext MakeContext(Session session, int depth = 0) {
    DeepSeekClient client = Client;
    return new ToolContext {
      Workspace = session.Workspace,
      Depth = depth,
      RecordChange = c => OnEvent(new AgentEvent.Change(c)),
      Scheduler = Scheduler.Shared,
      Plugins = PluginEngine.Shared,
      MakeSubloop = () => {
        AgentLoop l = new AgentLoop { Client = client };
        l.Approve = Approve;
        l.AllowedTools = AllowedTools;
        l.AutonomyCap = AutonomyCap ?? Autonomy.Ask;
        return l;
      },
    };
  }

  public async Task<Session> Run(Session session, string userText, List<Attachment>? attachments = null, string? wireContent = null) {
    Session s = session;
    CancellationToken ct = ResetCancellation();
    int turn = s.Messages.Count > 0 ? s.Messages.Max(m => m.Turn) : 0;
    string content = userText;
    foreach (Attachment a in attachments ?? new List<Attachment>())
      if (a.ExtractedText.Length > 0)
        content += AttachmentBlock(a);
    if (wireContent != null) content = wireContent;
    ToolContext ctx = MakeContext(s);
    ChangeRecorder changeRecorder = new ChangeRecorder(c => OnEvent(new AgentEvent.Change(c)));
    ctx.RecordChange = changeRecorder.Record;

    Message userMsg = new Message { Role = Role.User, Content = userText, Turn = turn + 1 };
    s.Messages.Add(userMsg);
    OnEvent(new AgentEvent.User(userMsg));
    s.Wire.Add(new WireMessage { Role = Role.User, Content = content });
    if (s.Messages.Count == 1 && s.Title == "New session")
      s.Title = Graphemes.Prefix(userText, 60);
    s.Updated = DateTimeOffset.UtcNow;

    const int maxTurns = 40;
    int firstTurn = turn;
    List<ToolSpec> specs = ToolSpecs();

    while (turn - firstTurn < maxTurns && !Cancelled) {
      turn++;
      changeRecorder.SetTurn(turn);
      int runTurn = turn - firstTurn;
      OnEvent(new AgentEvent.Status(runTurn == 1 ? "Deep diving..." : $"Turn {runTurn}"));

      Message msg = new Message { Role = Role.Assistant, Turn = turn };
      OnEvent(new AgentEvent.AssistantStart(msg.Id));

      Dictionary<int, WireToolCall> calls = new Dictionary<int, WireToolCall>();
      try {
        await foreach (StreamEvent ev in Client.Stream(s.Wire, specs, ct)) {
          if (Cancelled) break;
          switch (ev) {
            case StreamEvent.Text t:
              msg.Content += t.Content;
              OnEvent(new AgentEvent.Text(msg.Id, t.Content));
              break;
            case StreamEvent.Reasoning r:
              msg.Reasoning += r.Content;
              OnEvent(new AgentEvent.Reasoning(msg.Id, r.Content));
              break;
            case StreamEvent.ToolCall tc:
              if (!calls.TryGetValue(tc.Index, out WireToolCall? c))
                c = new WireToolCall { Id = "", Function = new WireToolCall.WireFunction { Name = "", Arguments = "" } };
              if (tc.Id != null) c.Id = tc.Id;
              if (tc.Name != null) c.Function.Name = tc.Name;
              if (tc.ArgsDelta != null) c.Function.Arguments += tc.ArgsDelta;
              calls[tc.Index] = c;
              break;
            case StreamEvent.Usage:
            case StreamEvent.Done:
              break;
          }
        }
      } catch (Exception error) {
        if (!Cancelled) {
          msg.Content += $"\n\n**(error)** {error.Message}";
          OnEvent(new AgentEvent.Text(msg.Id, $"\n\n**(error)** {error.Message}"));
        }
        if (msg.Content.Length == 0 && msg.Reasoning.Length == 0 && msg.Steps.Count == 0) {
          OnEvent(new AgentEvent.DiscardAssistant(msg.Id));
        } else {
          s.Messages.Add(msg);
          s.Updated = DateTimeOffset.UtcNow;
          s.Wire.Add(new WireMessage {
            Role = Role.Assistant,
            Content = msg.Content.Length == 0 ? null : msg.Content,
            ReasoningContent = msg.Reasoning.Length == 0 ? null : msg.Reasoning,
          });
        }
        if (!Cancelled) OnEvent(new AgentEvent.Failed(error.Message));
        s.Changes.AddRange(changeRecorder.Take());
        OnEvent(new AgentEvent.Done());
        return s;
      }

      List<WireToolCall> sorted = Cancelled
          ? new List<WireToolCall>()
          : calls.Keys.OrderBy(k => k).Select(k => calls[k]).ToList();
      if (Cancelled && msg.Content.Length == 0 && msg.Reasoning.Length == 0 && msg.Steps.Count == 0) {
        OnEvent(new AgentEvent.DiscardAssistant(msg.Id));
        break;
      }
      s.Wire.Add(new WireMessage {
        Role = Role.Assistant,
        Content = msg.Content.Length == 0 ? null : msg.Content,
        ReasoningContent = msg.Reasoning.Length == 0 ? null : msg.Reasoning,
        ToolCalls = sorted.Count == 0 ? null : sorted,
      });

      if (sorted.Count == 0 || Cancelled) {
        if (msg.Content.Length == 0 && msg.Reasoning.Length == 0 && msg.Steps.Count == 0)
          OnEvent(new AgentEvent.DiscardAssistant(msg.Id));
        else {
          s.Messages.Add(msg);
          s.Updated = DateTimeOffset.UtcNow;
        }
        break;
      }

      foreach (WireToolCall call in sorted) {
        if (Cancelled) {
          s.Wire.Add(new WireMessage { Role = Role.Tool, Content = "Cancelled before execution.", ToolCallId = call.Id, Name = call.Function.Name });
          continue;
        }
        Step step = new Step { Name = call.Function.Name, Payload = call.Function.Arguments, Status = StepStatus.Running };
        OnEvent(new AgentEvent.StepStart(msg.Id, step));
        DateTime started = DateTime.UtcNow;
        string result;
        try {
          result = await Execute(call, ctx, specs);
          step.Status = StepStatus.Ok;
        } catch (ToolError te) when (te.ErrorKind == ToolError.Kind.Denied) {
          step.Status = StepStatus.Denied;
          step.Result = "Denied by user.";
          s.Wire.Add(new WireMessage { Role = Role.Tool, Content = "Tool call denied by user.", ToolCallId = call.Id, Name = call.Function.Name });
          step.DurationMS = (int)((DateTime.UtcNow - started).TotalMilliseconds);
          msg.Steps.Add(step);
          OnEvent(new AgentEvent.StepFinish(msg.Id, step));
          continue;
        } catch (Exception error) {
          step.Status = StepStatus.Error;
          step.Result = $"error: {error.Message}";
          s.Wire.Add(new WireMessage { Role = Role.Tool, Content = $"error: {error.Message}", ToolCallId = call.Id, Name = call.Function.Name });
          step.DurationMS = (int)((DateTime.UtcNow - started).TotalMilliseconds);
          msg.Steps.Add(step);
          OnEvent(new AgentEvent.StepFinish(msg.Id, step));
          continue;
        }
        step.Result = result;
        step.DurationMS = (int)((DateTime.UtcNow - started).TotalMilliseconds);
        step.Status = StepStatus.Ok;
        msg.Steps.Add(step);
        OnEvent(new AgentEvent.StepFinish(msg.Id, step));
        s.Wire.Add(new WireMessage { Role = Role.Tool, Content = Graphemes.Prefix(result, 60_000), ToolCallId = call.Id, Name = call.Function.Name });
      }
      if (msg.Content.Length == 0 && msg.Reasoning.Length == 0 && msg.Steps.Count == 0)
        OnEvent(new AgentEvent.DiscardAssistant(msg.Id));
      else {
        s.Messages.Add(msg);
        s.Updated = DateTimeOffset.UtcNow;
      }
      specs = ToolSpecs();
      s.Wire = PruneOldToolResults(s.Wire);
    }
    s.Wire = RepairDanglingToolCalls(s.Wire);

    if (turn - firstTurn >= maxTurns) OnEvent(new AgentEvent.Status("Stopped: turn limit reached"));
    s.Changes.AddRange(changeRecorder.Take());
    OnEvent(new AgentEvent.Done());
    return s;
  }

  public static string AttachmentBlock(Attachment a) {
    static string Attr(string s) => s
        .Replace("&", "&amp;")
        .Replace("\"", "&quot;")
        .Replace("<", "&lt;")
        .Replace(">", "&gt;");
    string body = Regex.Replace(a.ExtractedText, Regex.Escape("</attachment"), "<\\/attachment",
        RegexOptions.IgnoreCase);
    return $"\n\n<attachment name=\"{Attr(a.Name)}\" path=\"{Attr(a.Path)}\">\n{body}\n</attachment>";
  }

  public async Task<string> RunHeadless(string prompt, ToolContext ctx, int maxTurns = 15) {
    CancellationToken ct = ResetCancellation();
    List<WireMessage> wire = new List<WireMessage> {
      new() { Role = Role.System, Content = $"You are a DeepSeek Harness subagent. Workspace: {ctx.Workspace}. Complete the task, reply with the result." },
      new() { Role = Role.User, Content = prompt },
    };
    List<ToolSpec> specs = ToolSpecs();
    int turn = 0;
    while (turn < maxTurns && !Cancelled) {
      turn++;
      string text = ""; string reasoning = ""; Dictionary<int, WireToolCall> calls = new Dictionary<int, WireToolCall>();
      await foreach (StreamEvent ev in Client.Stream(wire, specs, ct)) {
        if (Cancelled) break;
        switch (ev) {
          case StreamEvent.Text t: text += t.Content; break;
          case StreamEvent.Reasoning r: reasoning += r.Content; break;
          case StreamEvent.ToolCall tc:
            if (!calls.TryGetValue(tc.Index, out WireToolCall? c))
              c = new WireToolCall { Id = "", Function = new WireToolCall.WireFunction { Name = "", Arguments = "" } };
            if (tc.Id != null) c.Id = tc.Id;
            if (tc.Name != null) c.Function.Name = tc.Name;
            if (tc.ArgsDelta != null) c.Function.Arguments += tc.ArgsDelta;
            calls[tc.Index] = c;
            break;
          default: break;
        }
      }
      if (Cancelled) throw new OperationCanceledException(ct);
      List<WireToolCall> sorted = calls.Keys.OrderBy(k => k).Select(k => calls[k]).ToList();
      wire.Add(new WireMessage {
        Role = Role.Assistant,
        Content = text.Length == 0 ? null : text,
        ReasoningContent = reasoning.Length == 0 ? null : reasoning,
        ToolCalls = sorted.Count == 0 ? null : sorted,
      });
      if (sorted.Count == 0) return text;
      foreach (WireToolCall? call in sorted) {
        if (Cancelled) throw new OperationCanceledException(ct);
        string result;
        try { result = await Execute(call, ctx, specs); } catch (OperationCanceledException) { throw; } catch (Exception error) { result = $"error: {error.Message}"; }
        wire.Add(new WireMessage { Role = Role.Tool, Content = Graphemes.Prefix(result, 60_000), ToolCallId = call.Id, Name = call.Function.Name });
      }
      specs = ToolSpecs();
      wire = PruneOldToolResults(wire);
      wire = RepairDanglingToolCalls(wire);
    }
    if (Cancelled) throw new OperationCanceledException(ct);
    return "(subagent reached turn limit)";
  }

  public static List<WireMessage> PruneOldToolResults(List<WireMessage> wire, int keepTurns = 8,
      int budget = 400_000, int threshold = 8_192, int head = 4_096, int tail = 1_024) {
    int total = wire.Sum(m => m.Content != null ? Encoding.UTF8.GetByteCount(m.Content) : 0);
    if (total <= budget) return wire;
    int assistantTurns = 0;
    int cutoff = wire.Count;
    for (int i = wire.Count - 1; i >= 0; i--) {
      if (wire[i].Role == Role.Assistant && wire[i].ToolCalls != null) {
        assistantTurns++;
        if (assistantTurns >= keepTurns) { cutoff = i; break; }
      }
    }
    if (cutoff >= wire.Count || cutoff <= 0) return wire;
    return wire.Select((m, i) => {
      if (i >= cutoff || m.Role != Role.Tool || m.Content == null) return m;
      string c = m.Content;
      int bytes = Encoding.UTF8.GetByteCount(c);
      if (bytes <= threshold) return m;
      return new WireMessage {
        Role = m.Role,
        Content = Graphemes.Prefix(c, head)
        + $"\n…(pruned from {bytes} bytes to fit the context budget)…\n"
        + Graphemes.Suffix(c, tail),
        ReasoningContent = m.ReasoningContent,
        ToolCalls = m.ToolCalls,
        ToolCallId = m.ToolCallId,
        Name = m.Name,
      };
    }).ToList();
  }

  public static List<WireMessage> RepairDanglingToolCalls(List<WireMessage> wire) {
    HashSet<string> answered = new HashSet<string>(StringComparer.Ordinal);
    foreach (WireMessage m in wire)
      if (m.Role == Role.Tool && m.ToolCallId != null)
        answered.Add(m.ToolCallId);
    List<WireMessage> outp = new List<WireMessage>(wire.Count);
    int i = 0;
    while (i < wire.Count) {
      WireMessage m = wire[i];
      outp.Add(m);
      i++;
      if (m.Role != Role.Assistant || m.ToolCalls == null || m.ToolCalls.Count == 0) continue;
      while (i < wire.Count && wire[i].Role == Role.Tool) {
        outp.Add(wire[i]);
        i++;
      }
      foreach (WireToolCall call in m.ToolCalls) {
        if (answered.Contains(call.Id)) continue;
        answered.Add(call.Id);
        outp.Add(new WireMessage { Role = Role.Tool, Content = "Cancelled before execution.", ToolCallId = call.Id, Name = call.Function.Name });
      }
    }
    return outp;
  }

  private List<ToolSpec> ToolSpecs() {
    HashSet<string> allowed = AllowedTools ?? AgentProfiles.Profile(Settings.Shared.AgentProfile).NativeTools;
    List<ToolSpec> specs = Tools.All().Where(t => allowed.Contains(t.Spec.Name)).Select(t => t.Spec).ToList();
    specs.AddRange(PluginEngine.Shared.AgentToolSpecs());
    specs.AddRange(MCPHub.Shared.ToolSpecs());
    if (AllowedTools != null) specs = specs.Where(s => AllowedTools.Contains(s.Name)).ToList();
    return specs;
  }

  private async Task<string> Execute(WireToolCall call, ToolContext ctx, List<ToolSpec> specs) {
    string name = call.Function.Name;
    JsonObject args = Json.Object(call.Function.Arguments);

    if (!specs.Any(s => s.Name == name))
      throw ToolError.Failed($"tool not available: {name}");

    if (PluginEngine.Shared.AgentToolSpecs().Any(s => s.Name == name)) {
      if (Tools.Category(ToolCategory.Meta, Autonomy) && !(await Approve(name, call.Function.Arguments)))
        throw ToolError.Denied;
      string? result = await PluginEngine.Shared.InvokeTool(name, args);
      if (result == null) throw ToolError.Failed($"plugin tool unavailable: {name}");
      return result;
    }
    if (MCPHub.Shared.Owns(name)) {
      if (Tools.Category(MCPHub.Shared.Category(name, args), Autonomy)
          && !(await Approve(MCPHub.Shared.DisplayName(name, args) ?? name, Summarize(call))))
        throw ToolError.Denied;
      return await MCPHub.Shared.Call(name, args);
    }
    Tool tool = Tools.All().FirstOrDefault(t => t.Spec.Name == name)
        ?? throw ToolError.Failed($"unknown tool {name}");
    ToolContext ctx2 = ctx;
    if (name == "bash" && args.Bool("unsandboxed") && ctx2.Sandbox != SandboxMode.FullAccess) {
      bool ok = await Approve(name, "Outside the sandbox: " + Summarize(call));
      if (!ok) throw ToolError.Failed("The user declined running this command outside the sandbox.");
      ctx2 = new ToolContext(ctx2) { Sandbox = SandboxMode.FullAccess };
    } else if (Tools.Category(tool.Category, Autonomy)) {
      bool ok = await Approve(name, Summarize(call));
      if (!ok) throw ToolError.Denied;
    }
    return await tool.Run(args, ctx2);
  }

  private static string Summarize(WireToolCall call) {
    JsonObject o = Json.Object(call.Function.Arguments);
    return call.Function.Name switch {
      "bash" => o.Str("command") ?? call.Function.Arguments,
      "read" or "write" or "edit" => o.Str("file_path") ?? call.Function.Arguments,
      "grep" => $"{o.Str("pattern") ?? ""} in {o.Str("path") ?? "."}",
      "web_fetch" => o.Str("url") ?? "",
      "web_search" => o.Str("query") ?? "",
      _ => call.Function.Arguments,
    };
  }
}
