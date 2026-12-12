using System.Text.Json;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Dsh;
using Dsh.Web;

WebApplicationBuilder builder = WebApplication.CreateBuilder(args);
builder.Services.AddRazorPages();
builder.Services.Configure<Microsoft.AspNetCore.Http.Features.FormOptions>(o => {
  o.MultipartBodyLengthLimit = 128L * 1024 * 1024;
});
builder.Services.AddSingleton(AgentService.Shared);
builder.WebHost.UseUrls("http://127.0.0.1:5280");

bool preview = Preview.Enabled;
if (preview) Preview.Seed();

WebApplication app = builder.Build();

app.UseStaticFiles();
app.UseRouting();
app.MapRazorPages();

Scheduler.Shared.RunTask = task => {
  if (ModelCatalog.Shared.State is not State.Ready) return null;
  Session value = SessionStore.Shared.NewSession(task.Workspace);
  value.Title = task.Title;
  value.Model = ModelCatalog.PreferredModel(ModelCatalog.Shared.Models, Settings.Shared.Model, value.Model);
  value.SystemPromptInit(value.Model);
  value.ScheduledTaskID = task.Id;
  AgentService.Shared.StartAutomation(value, task.Prompt);
  return value.Id;
};
Scheduler.Shared.OnChange += () => { };
if (!preview) MCPHub.Shared.StartEnabled();
ModelCatalog.Shared.Refresh();
AppDomain.CurrentDomain.ProcessExit += (_, _) => { SessionStore.Shared.Flush(); MCPHub.Shared.StopAll(); };

static JsonObject Ok() => new() { ["ok"] = true };
static IResult BadId() => Results.Json(new JsonObject { ["error"] = "invalid id" }, DshJson.Options, statusCode: 400);
static string U(Guid g) => g.ToString("D").ToUpperInvariant();

static JsonObject SettingsJson() => new() {
  ["apiKey"] = Settings.Shared.ApiKey,
  ["keychainError"] = Settings.Shared.KeychainError,
  ["provider"] = Settings.Shared.Provider,
  ["providers"] = new JsonArray(ProviderPreset.All.Select(p =>
      (JsonNode)new JsonObject {
        ["id"] = p.Id,
        ["name"] = p.Name,
        ["baseURL"] = p.BaseURL,
        ["defaultModel"] = p.DefaultModel,
        ["keyHint"] = p.KeyHint,
      }).ToArray()),
  ["baseURL"] = Settings.Shared.BaseURL,
  ["model"] = Settings.Shared.Model,
  ["agentProfile"] = Settings.Shared.AgentProfile,
  ["autonomy"] = Settings.Shared.Autonomy.ToString(),
  ["sandboxMode"] = Settings.Shared.SandboxMode.ToString(),
  ["sandboxNetwork"] = Settings.Shared.SandboxNetwork,
  ["sandboxProtectSecrets"] = Settings.Shared.SandboxProtectSecrets,
  ["workspace"] = Settings.Shared.Workspace,
  ["appearance"] = Settings.Shared.Appearance,
  ["sidebarWidth"] = Settings.Shared.SidebarWidth,
  ["inspectorWidth"] = Settings.Shared.InspectorWidth,
  ["sandboxAvailable"] = SandboxPolicy.IsAvailable,
  ["sessionsDir"] = Settings.SessionsDir,
  ["pluginsDir"] = Settings.PluginsDir,
};

static JsonObject ProfileJson(Profile p) => new() {
  ["id"] = p.Id,
  ["order"] = p.Order,
  ["personaPrefix"] = p.PersonaPrefix,
  ["personaComplete"] = p.PersonaComplete,
  ["hasTimeContext"] = p.HasTimeContext,
  ["instructionsMaxBytes"] = p.InstructionsMaxBytes,
  ["nativeTools"] = new JsonArray(p.NativeTools.OrderBy(x => x).Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
  ["unsupportedTools"] = new JsonArray(p.UnsupportedTools.Select(x => (JsonNode?)JsonValue.Create(x)).ToArray()),
  ["capabilitySummary"] = AgentProfiles.CapabilitySummary(p),
};

static JsonObject PluginJson(PluginRecord r) => new() {
  ["id"] = r.Id,
  ["name"] = r.Name,
  ["version"] = r.Version,
  ["desc"] = r.Desc,
  ["kind"] = r.Kind.ToString().ToLowerInvariant(),
  ["enabled"] = r.Enabled,
  ["broken"] = r.Broken,
};

static JsonObject McpConfigJson(MCPServerConfig c, MCPHub hub) {
  MCPConnection? conn = hub.Connection(c.Name);
  string status = !c.Enabled ? "Off"
      : conn == null ? "Starting…"
      : conn.State switch {
        MCPConnection.ConnState.Starting => "Starting…",
        MCPConnection.ConnState.Ready => $"{conn.Tools.Count} tool(s)" + (MCPHub.Shared.CachedSchemaSize(conn.Tools) > MCPHub.DirectBudget ? " · loaded on demand" : ""),
        MCPConnection.ConnState.Failed f => $"Failed: {f.Message}",
        _ => "Off",
      };
  return new JsonObject {
    ["name"] = c.Name,
    ["command"] = c.Command,
    ["args"] = new JsonArray(c.Args.Select(a => (JsonNode?)JsonValue.Create(a)).ToArray()),
    ["env"] = c.Env.Count == 0 ? null : Json.Parse(Json.Compact(c.Env)) as JsonObject,
    ["enabled"] = c.Enabled,
    ["status"] = status,
  };
}

static JsonObject AutomationJson(AutomationTask t) => new() {
  ["id"] = U(t.Id),
  ["title"] = t.Title,
  ["prompt"] = t.Prompt,
  ["workspace"] = t.Workspace,
  ["schedule"] = Schedule.ToNode(t.Schedule),
  ["scheduleSummary"] = t.Schedule.Summary,
  ["enabled"] = t.Enabled,
  ["nextFire"] = t.NextFire,
  ["runs"] = new JsonArray(t.Runs.Select(r => (JsonNode?)new JsonObject {
    ["id"] = U(r.Id),
    ["date"] = r.Date,
    ["sessionID"] = U(r.SessionID),
    ["status"] = r.Status.ToString().ToLowerInvariant(),
    ["message"] = r.Message,
  }).ToArray()),
};

app.MapGet("/api/bootstrap", () => {
  JsonObject o = new JsonObject {
    ["sessions"] = new JsonArray(SessionStore.Shared.Sessions.Select(s => {
      JsonObject j = AgentService.SessionJson(s);
      j["running"] = AgentService.Shared.IsRunning(s.Id);
      return (JsonNode?)j;
    }).ToArray()),
    ["settings"] = SettingsJson(),
    ["profiles"] = new JsonArray(AgentProfiles.All.Select(p => (JsonNode?)ProfileJson(p)).ToArray()),
    ["models"] = new JsonArray(ModelCatalog.Shared.Models.Select(m => (JsonNode?)JsonValue.Create(m)).ToArray()),
    ["modelState"] = ModelCatalog.Shared.State switch {
      State.Ready => "ready",
      State.Loading => "loading",
      State.Disconnected => "disconnected",
      State.Failed f => "failed",
      _ => "disconnected",
    },
    ["modelError"] = ModelCatalog.Shared.State is State.Failed fe0 ? fe0.Error : null,
    ["plugins"] = new JsonArray(PluginEngine.Shared.Records.Select(p => (JsonNode?)PluginJson(p)).ToArray()),
    ["slashCommands"] = new JsonArray(PluginEngine.Shared.SlashCommands().Select(c => (JsonNode?)new JsonObject {
      ["plugin"] = c.Plugin,
      ["name"] = c.Name,
      ["template"] = c.Template,
    }).ToArray()),
    ["mcp"] = new JsonArray(MCPHub.Shared.Configs.Select(c => (JsonNode?)McpConfigJson(c, MCPHub.Shared)).ToArray()),
    ["automations"] = new JsonArray(Scheduler.Shared.Tasks.Select(t => (JsonNode?)AutomationJson(t)).ToArray()),
    ["undecryptable"] = new JsonArray(SessionStore.Shared.Undecryptable.Select(kv => (JsonNode?)new JsonObject {
      ["id"] = U(kv.Key),
      ["reason"] = kv.Value,
    }).ToArray()),
    ["sandboxAvailable"] = SandboxPolicy.IsAvailable,
  };
  return Results.Json(o, DshJson.Options);
});

app.MapPost("/api/render", async (HttpRequest req) => {
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  string text = body["text"]?.GetValue<string>() ?? "";
  return Results.Json(new JsonObject { ["html"] = MarkdownHtml.Render(text) }, DshJson.Options);
});

app.MapPost("/api/render-batch", async (HttpRequest req) => {
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  JsonArray texts = body["texts"] as JsonArray ?? new JsonArray();
  JsonArray html = new JsonArray();
  foreach (JsonNode? t in texts) html.Add(MarkdownHtml.Render(t?.GetValue<string>() ?? ""));
  return Results.Json(new JsonObject { ["html"] = html }, DshJson.Options);
});

static JsonObject SessionSummaryJson(Session s) {
  JsonObject j = AgentService.SessionJson(s);
  j["running"] = AgentService.Shared.IsRunning(s.Id);
  return j;
}

static IResult UpdateSession(string id, JsonObject body) {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  Session? s = AgentService.Shared.FindSession(g);
  if (s == null) return Results.Json(new JsonObject { ["error"] = "unknown session" }, DshJson.Options, statusCode: 404);

  if (body.TryGetPropertyValue("title", out JsonNode? titleNode)) {
    string? title = titleNode?.GetValue<string>()?.Trim();
    if (string.IsNullOrEmpty(title))
      return Results.Json(new JsonObject { ["error"] = "title is required" }, DshJson.Options, statusCode: 400);
    s.Title = title;
  }
  if (body.TryGetPropertyValue("workspace", out JsonNode? wsNode)) {
    string? ws = wsNode?.GetValue<string>()?.Trim();
    if (!string.IsNullOrEmpty(ws)) s.Workspace = ws;
  }
  if (body.TryGetPropertyValue("model", out JsonNode? modelNode)) {
    string? model = modelNode?.GetValue<string>()?.Trim();
    if (!string.IsNullOrEmpty(model)) s.Model = model;
  }

  s.Updated = DateTimeOffset.UtcNow;
  SessionStore.Shared.Touch(s);
  return Results.Json(SessionSummaryJson(s), DshJson.Options);
}

app.MapGet("/api/sessions", (string? q) => {
  Session[] list = string.IsNullOrWhiteSpace(q)
      ? SessionStore.Shared.Sessions
      : SessionStore.Shared.Search(q);
  return Results.Json(new JsonArray(list.Select(s => (JsonNode?)SessionSummaryJson(s)).ToArray()), DshJson.Options);
});

app.MapGet("/api/sessions/search", (string? q) => {
  Session[] list = SessionStore.Shared.Search(q);
  return Results.Json(new JsonArray(list.Select(s => (JsonNode?)SessionSummaryJson(s)).ToArray()), DshJson.Options);
});

app.MapPost("/api/sessions", (JsonObject body) => {
  string? workspace = body["workspace"]?.GetValue<string>();
  if (string.IsNullOrEmpty(workspace)) workspace = Settings.Shared.Workspace;
  Session s = SessionStore.Shared.NewSession(workspace);
  return Results.Json(AgentService.SessionJson(s), DshJson.Options);
});

app.MapGet("/api/sessions/{id}", (string id) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  Session s = AgentService.Shared.GetSession(g);
  JsonObject j = AgentService.SessionJson(s);
  j["running"] = AgentService.Shared.IsRunning(s.Id);
  return Results.Json(j, DshJson.Options);
});

app.MapPut("/api/sessions/{id}", UpdateSession);
app.MapPatch("/api/sessions/{id}", UpdateSession);

app.MapDelete("/api/sessions/{id}", (string id) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  if (AgentService.Shared.IsRunning(g)) return Results.Json(new JsonObject { ["error"] = "session is running" }, statusCode: 409);
  SessionStore.Shared.Delete(g);
  return Results.Json(Ok(), DshJson.Options);
});

app.MapPost("/api/sessions/{id}/send", async (string id, HttpRequest req) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  string text = body["text"]?.GetValue<string>() ?? "";
  string? wireContent = body["wireContent"]?.GetValue<string>();
  Session? session = AgentService.Shared.FindSession(g);
  if (session == null)
    return Results.Json(new JsonObject { ["error"] = "unknown session", ["ok"] = false }, statusCode: 404);

  string? model = body["model"]?.GetValue<string>();
  if (!string.IsNullOrEmpty(model) && ModelCatalog.Shared.Models.Contains(model))
    session.Model = model;

  string prompt = text;
  if (text.StartsWith('/')) {
    string[] parts = text.Substring(1).Split(' ', 2, StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length > 0) {
      string? expanded = PluginEngine.Shared.ExpandCommand(parts[0], parts.Length > 1 ? parts[1] : "");
      if (expanded != null) prompt = expanded;
    }
  }

  List<Attachment> attachments = new List<Attachment>();
  ToolContext ctx = new ToolContext { Workspace = session.Workspace };
  List<string> filePaths = new List<string>();
  foreach (string token in text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)) {
    if (!token.StartsWith('@')) continue;
    string raw = token.Substring(1);
    if (raw.StartsWith('/') || raw.StartsWith('~')) continue;
    string resolved;
    try { resolved = ToolContext.ResolveChecked(raw, session.Workspace); } catch { continue; }
    try {
      FileAttributes info = File.GetAttributes(resolved);
      if (!File.Exists(resolved)) continue;
      long len = new FileInfo(resolved).Length;
      if (len > 50_000_000) continue;
      filePaths.Add(resolved);
    } catch { }
  }
  if (filePaths.Count > 0)
    attachments.AddRange(await Extract.Attachments(filePaths));

  if (string.IsNullOrWhiteSpace(prompt) && attachments.Count == 0)
    return Results.Json(new JsonObject { ["error"] = "empty message" }, statusCode: 400);

  AgentService.Shared.Adopt(session);
  SessionStore.Shared.Touch(session);

  bool started = AgentService.Shared.StartRun(g, prompt, attachments, wireContent);
  return Results.Json(new JsonObject { ["ok"] = started }, DshJson.Options);
});

app.MapPost("/api/sessions/{id}/cancel", (string id) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  bool ok = AgentService.Shared.Cancel(g);
  return Results.Json(new JsonObject { ["ok"] = ok }, DshJson.Options);
});

app.MapGet("/api/sessions/{id}/events", async (string id, HttpContext http) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  http.Response.ContentType = "text/event-stream";
  http.Response.Headers.CacheControl = "no-cache";
  http.Response.Headers.Connection = "keep-alive";
  await http.Response.StartAsync();
  Channel<JsonObject> channel = AgentService.Shared.Subscribe(g);
  ChannelReader<JsonObject> reader = channel.Reader;
  JsonObject snap = AgentService.SessionJson(AgentService.Shared.GetSession(g));
  snap["running"] = AgentService.Shared.IsRunning(g);
  await WriteSse(http.Response, AgentService.Ev("snapshot", ("session", snap)));
  int ping = 0;
  using PeriodicTimer timer = new PeriodicTimer(TimeSpan.FromSeconds(15));
  try {
    while (await reader.WaitToReadAsync(http.RequestAborted)) {
      while (reader.TryRead(out JsonObject? evt))
        await WriteSse(http.Response, evt);
      if (await timer.WaitForNextTickAsync(http.RequestAborted)) {
        ping++;
        await http.Response.WriteAsync($": ping {ping}\n\n");
        await http.Response.Body.FlushAsync(http.RequestAborted);
      }
    }
  } catch (OperationCanceledException) { } finally {
    AgentService.Shared.Unsubscribe(g, channel);
  }
  return Results.Empty;
});

static async Task WriteSse(HttpResponse resp, JsonObject evt) {
  await resp.WriteAsync($"data: {AgentService.Serialize(evt)}\n\n");
  await resp.Body.FlushAsync();
}

app.MapPost("/api/approvals/{id}", (string id, JsonObject body) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  bool allow = body["allow"]?.GetValue<bool>() ?? false;
  bool ok = AgentService.Shared.ResolveApproval(g, allow);
  return Results.Json(new JsonObject { ["ok"] = ok }, DshJson.Options);
});

app.MapPost("/api/sessions/{id}/branch", (string id, JsonObject body) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  Session s = AgentService.Shared.GetSession(g);
  int turn = body["turn"]?.GetValue<int>() ?? 0;
  if (AgentService.Shared.IsRunning(s.Id)) return Results.Json(new JsonObject { ["error"] = "running" }, statusCode: 409);
  Session? copy = SessionEditing.Branch(s, turn);
  if (copy == null) return Results.Json(new JsonObject { ["error"] = "This conversation's history is inconsistent; it can't be branched safely." }, statusCode: 409);
  SessionStore.Shared.Adopt(copy);
  return Results.Json(AgentService.SessionJson(copy), DshJson.Options);
});

app.MapPost("/api/sessions/{id}/rewind", (string id, JsonObject body) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  Session s = AgentService.Shared.GetSession(g);
  int k = body["keepingTurns"]?.GetValue<int>() ?? 0;
  if (AgentService.Shared.IsRunning(s.Id)) return Results.Json(new JsonObject { ["error"] = "running" }, statusCode: 409);
  (Session Session, List<FileChange> Dropped)? trunc = SessionEditing.Truncated(s, k);
  if (trunc == null) return Results.Json(new JsonObject { ["error"] = "This conversation's history is inconsistent; it can't be rewound safely." }, statusCode: 409);
  (Session? kept, List<FileChange>? dropped) = trunc.Value;
  SessionEditing.RestorePlan plan = SessionEditing.RestorePlanFor(dropped, SessionEditing.ReadText);
  int later = SessionEditing.TurnCount(s) - (k + 1);
  return Results.Json(new JsonObject {
    ["plan"] = new JsonObject {
      ["restores"] = new JsonArray(plan.Restores.Select(r => (JsonNode?)new JsonObject {
        ["path"] = r.Path,
        ["action"] = r.Action is SessionEditing.RestorePlan.Action.Delete ? "delete" : "write",
      }).ToArray()),
      ["conflicts"] = new JsonArray(plan.Conflicts.Select(c => (JsonNode?)JsonValue.Create(c)).ToArray()),
      ["unrestorable"] = new JsonArray(plan.Unrestorable.Select(c => (JsonNode?)JsonValue.Create(c)).ToArray()),
    },
    ["laterTurns"] = later,
    ["kept"] = AgentService.SessionJson(kept),
  }, DshJson.Options);
});

app.MapPost("/api/sessions/{id}/rewind/apply", async (string id, HttpRequest req) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  Session s = AgentService.Shared.GetSession(g);
  int k = body["keepingTurns"]?.GetValue<int>() ?? 0;
  (Session Session, List<FileChange> Dropped)? trunc = SessionEditing.Truncated(s, k);
  if (trunc == null) return Results.Json(new JsonObject { ["error"] = "inconsistent history" }, statusCode: 409);
  (Session? kept, List<FileChange>? dropped) = trunc.Value;
  SessionEditing.RestorePlan plan = SessionEditing.RestorePlanFor(dropped, SessionEditing.ReadText);
  List<string> failures = SessionEditing.Apply(plan);
  SessionStore.Shared.Touch(kept);
  return Results.Json(new JsonObject {
    ["session"] = AgentService.SessionJson(kept),
    ["failures"] = new JsonArray(failures.Select(f => (JsonNode?)JsonValue.Create(f)).ToArray()),
  }, DshJson.Options);
});

app.MapPost("/api/sessions/{id}/regenerate", async (string id, HttpRequest req) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  Session s = AgentService.Shared.GetSession(g);
  if (AgentService.Shared.IsRunning(s.Id)) return Results.Json(new JsonObject { ["error"] = "running" }, statusCode: 409);
  List<int> starts = SessionEditing.TurnStarts(s);
  if (starts.Count == 0) return Results.Json(new JsonObject { ["error"] = "nothing to regenerate" }, statusCode: 409);
  int last = starts[^1];
  string visible = s.Messages[last].Content;
  string? sent = s.Wire.LastOrDefault(w => w.Role == Role.User)?.Content;
  int k = starts.Count - 2;
  if (k >= -1) {
    (Session Session, List<FileChange> Dropped)? trunc = SessionEditing.Truncated(s, k);
    if (trunc != null) {
      (Session? kept, List<FileChange>? dropped) = trunc.Value;
      SessionEditing.RestorePlan plan = SessionEditing.RestorePlanFor(dropped, SessionEditing.ReadText);
      if (!plan.IsEmpty) SessionEditing.Apply(plan);
      SessionStore.Shared.Touch(kept);
      AgentService.Shared.Adopt(kept);
      s = kept;
    }
  }
  AgentService.Shared.StartRun(g, visible, new List<Attachment>(), sent);
  return Results.Json(new JsonObject { ["ok"] = true, ["session"] = AgentService.SessionJson(s) }, DshJson.Options);
});

app.MapGet("/api/sessions/{id}/changes", (string id) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  Session s = AgentService.Shared.GetSession(g);
  JsonArray arr = new JsonArray();
  foreach (FileChange c in s.Changes) {
    List<DiffHunk> hunks = DiffEngine.Diff(c.Before, c.After);
    List<(string Tag, string Text)> rows = DiffEngine.Rows(hunks);
    (int adds, int removes) = DiffEngine.Counts(hunks);
    arr.Add(new JsonObject {
      ["id"] = U(c.Id),
      ["path"] = c.Path,
      ["turn"] = c.Turn,
      ["time"] = c.Time,
      ["created"] = c.Created,
      ["restorable"] = c.Restorable,
      ["adds"] = adds,
      ["removes"] = removes,
      ["rows"] = new JsonArray(rows.Select(r => (JsonNode?)new JsonObject {
        ["kind"] = r.Tag,
        ["text"] = r.Text,
      }).ToArray()),
    });
  }
  return Results.Json(new JsonObject { ["changes"] = arr }, DshJson.Options);
});

app.MapGet("/api/preview", (string sessionId, string path) => {
  if (!Guid.TryParse(sessionId, out Guid g)) return BadId();
  Session s = AgentService.Shared.GetSession(g);
  string resolved;
  try { resolved = ToolContext.ResolveChecked(path, s.Workspace); } catch (Exception ex) { return Results.Json(new JsonObject { ["error"] = ex.Message }, statusCode: 400); }
  if (!File.Exists(resolved))
    return Results.Json(new JsonObject { ["path"] = path, ["content"] = "(missing)" }, DshJson.Options);
  FileInfo info = new FileInfo(resolved);
  if (info.Length > 50_000_000)
    return Results.Json(new JsonObject { ["path"] = path, ["content"] = "(file too large to preview)" }, DshJson.Options);
  byte[] bytes = File.ReadAllBytes(resolved);
  bool isBinary = bytes.Take(8192).Contains((byte)0);
  string text = isBinary ? "(binary file)" : System.Text.Encoding.UTF8.GetString(bytes);
  if (text.Length > 300_000) text = text[..300_000];
  return Results.Json(new JsonObject { ["path"] = resolved, ["content"] = text, ["binary"] = isBinary }, DshJson.Options);
});

app.MapGet("/api/fs/browse", (string? path) => {
  string root = string.IsNullOrEmpty(path) ? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile) : path.ExpandingTilde();
  if (!Directory.Exists(root)) return Results.Json(new JsonObject { ["error"] = "no such directory" }, statusCode: 404);
  IEnumerable<JsonObject> dirs = Directory.GetDirectories(root).Select(d => new JsonObject { ["name"] = Path.GetFileName(d), ["path"] = d, ["dir"] = true }).Take(500);
  IEnumerable<JsonObject> files = Directory.GetFiles(root).Select(f => new JsonObject { ["name"] = Path.GetFileName(f), ["path"] = f, ["dir"] = false }).Take(500);
  return Results.Json(new JsonObject {
    ["path"] = Path.GetFullPath(root),
    ["entries"] = new JsonArray(dirs.Concat(files).Cast<JsonNode?>().ToArray()),
  }, DshJson.Options);
});

app.MapGet("/api/settings", () => Results.Json(SettingsJson(), DshJson.Options));

app.MapPost("/api/settings", async (HttpRequest req) => {
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  if (body["provider"] is JsonValue pv) Settings.Shared.Provider = pv.GetValue<string>();
  if (body["apiKey"] is JsonValue ak) { string v = ak.GetValue<string>(); if (!preview) Settings.Shared.ApiKey = v; }
  if (body["baseURL"] is JsonValue bu && Settings.Shared.Provider == "custom")
    Settings.Shared.BaseURL = bu.GetValue<string>().Trim();
  if (body["model"] is JsonValue m) Settings.Shared.Model = m.GetValue<string>();
  if (body["agentProfile"] is JsonValue ap) Settings.Shared.AgentProfile = ap.GetValue<string>();
  if (body["autonomy"] is JsonValue au && Enum.TryParse<Autonomy>(au.GetValue<string>(), true, out Autonomy a)) Settings.Shared.Autonomy = a;
  if (body["sandboxMode"] is JsonValue sm && Enum.TryParse<SandboxMode>(sm.GetValue<string>(), true, out SandboxMode m2)) Settings.Shared.SandboxMode = m2;
  if (body["sandboxNetwork"] is JsonValue sn) Settings.Shared.SandboxNetwork = sn.GetValue<bool>();
  if (body["sandboxProtectSecrets"] is JsonValue sp) Settings.Shared.SandboxProtectSecrets = sp.GetValue<bool>();
  if (body["workspace"] is JsonValue ws && Directory.Exists(ws.GetValue<string>())) Settings.Shared.Workspace = ws.GetValue<string>();
  if (body["appearance"] is JsonValue ap2) Settings.Shared.Appearance = ap2.GetValue<string>();
  if (body["sidebarWidth"] is JsonValue sw) Settings.Shared.SidebarWidth = sw.GetValue<double>();
  if (body["inspectorWidth"] is JsonValue iw) Settings.Shared.InspectorWidth = iw.GetValue<double>();
  ModelCatalog.Shared.Refresh();
  return Results.Json(SettingsJson(), DshJson.Options);
});

app.MapPost("/api/models/refresh", () => { ModelCatalog.Shared.Refresh(); return Results.Json(Ok(), DshJson.Options); });

app.MapGet("/api/dictation", () => Results.Json(new JsonObject {
  ["ready"] = Dictation.Shared.IsModelReady,
  ["state"] = Dictation.Shared.ModelState.ToString(),
  ["progress"] = Dictation.Shared.Progress,
  ["error"] = Dictation.Shared.ModelError,
  ["model"] = Dictation.ActiveModel.Id,
  ["models"] = new JsonArray(Dictation.Models.Select(m => (JsonNode)new JsonObject {
    ["id"] = m.Id,
    ["file"] = m.File,
    ["mb"] = (int)(m.Bytes / 1_048_576),
    ["wer"] = m.WerEn,
    ["note"] = m.Note,
    ["downloaded"] = File.Exists(Path.Combine(Dictation.ModelsDir, m.File)),
  }).ToArray()),
}, DshJson.Options));

app.MapPost("/api/dictation/model", async (HttpRequest req) => {
  if (req.ContentLength is > 0) {
    if (await JsonNode.ParseAsync(req.Body) is JsonObject body && body["model"] is JsonValue mv)
      Dictation.Shared.Select(mv.GetValue<string>());
  }
  _ = Dictation.Shared.EnsureModelAsync();
  return Results.Json(Ok(), DshJson.Options);
});

app.MapPost("/api/dictation/transcribe", async (HttpRequest req) => {
  if (!req.HasFormContentType) return Results.Json(new JsonObject { ["error"] = "expected multipart form" }, DshJson.Options);
  IFormCollection form = await req.ReadFormAsync();
  IFormFile? file = form.Files.GetFile("audio");
  if (file == null || file.Length == 0)
    return Results.Json(new JsonObject { ["error"] = "no audio" }, DshJson.Options);
  if (!Dictation.Shared.IsModelReady)
    return Results.Json(new JsonObject { ["error"] = "model not downloaded" }, DshJson.Options);
  try {
    await using Stream s = file.OpenReadStream();
    string text = await Dictation.Shared.TranscribeAsync(s, req.HttpContext.RequestAborted);
    return Results.Json(new JsonObject { ["text"] = text }, DshJson.Options);
  } catch (Exception ex) {
    return Results.Json(new JsonObject { ["error"] = ex.Message }, DshJson.Options);
  }
});

app.MapGet("/api/models", () => Results.Json(new JsonObject {
  ["state"] = ModelCatalog.Shared.State switch {
    State.Ready => "ready",
    State.Loading => "loading",
    State.Disconnected => "disconnected",
    State.Failed f => "failed",
    _ => "disconnected",
  },
  ["error"] = ModelCatalog.Shared.State is State.Failed fe ? fe.Error : null,
  ["models"] = new JsonArray(ModelCatalog.Shared.Models.Select(m => (JsonNode?)JsonValue.Create(m)).ToArray()),
}, DshJson.Options));

app.MapGet("/api/plugins", () => Results.Json(new JsonObject {
  ["plugins"] = new JsonArray(PluginEngine.Shared.Records.Select(p => (JsonNode?)PluginJson(p)).ToArray()),
  ["slashCommands"] = new JsonArray(PluginEngine.Shared.SlashCommands().Select(c => (JsonNode?)new JsonObject {
    ["plugin"] = c.Plugin,
    ["name"] = c.Name,
    ["template"] = c.Template,
  }).ToArray()),
  ["agentTools"] = new JsonArray(PluginEngine.Shared.AgentToolSpecs().Select(t => (JsonNode?)new JsonObject {
    ["name"] = t.Name,
    ["description"] = t.Description,
    ["parameters"] = t.Parameters.DeepClone(),
  }).ToArray()),
  ["pluginsDir"] = Settings.PluginsDir,
}, DshJson.Options));

app.MapPost("/api/plugins/reload", () => { PluginEngine.Shared.Reload(); return Results.Json(Ok(), DshJson.Options); });

app.MapPost("/api/plugins/install", async (HttpRequest req) => {
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  string path = body["path"]?.GetValue<string>() ?? "";
  try {
    string result = PluginEngine.Shared.Install(new Uri(Path.GetFullPath(path.ExpandingTilde())));
    return Results.Json(new JsonObject { ["ok"] = true, ["result"] = result }, DshJson.Options);
  } catch (Exception ex) { return Results.Json(new JsonObject { ["error"] = ex.Message }, statusCode: 400); }
});

app.MapPost("/api/plugins/{id}/toggle", (string id, JsonObject body) => {
  try { PluginEngine.Shared.SetEnabled(id, body["enabled"]?.GetValue<bool>() ?? false); return Results.Json(Ok(), DshJson.Options); } catch (Exception ex) { return Results.Json(new JsonObject { ["error"] = ex.Message }, statusCode: 400); }
});

app.MapPost("/api/plugins/{id}/uninstall", (string id) => {
  try { PluginEngine.Shared.Uninstall(id); return Results.Json(Ok(), DshJson.Options); } catch (Exception ex) { return Results.Json(new JsonObject { ["error"] = ex.Message }, statusCode: 400); }
});

app.MapGet("/api/mcp", () => Results.Json(new JsonObject {
  ["servers"] = new JsonArray(MCPHub.Shared.Configs.Select(c => (JsonNode?)McpConfigJson(c, MCPHub.Shared)).ToArray()),
  ["tools"] = new JsonArray(MCPHub.Shared.ToolSpecs().Select(t => (JsonNode?)new JsonObject {
    ["name"] = t.Name,
    ["description"] = t.Description,
    ["parameters"] = t.Parameters.DeepClone(),
  }).ToArray()),
  ["computerUseAvailable"] = MCPHub.ComputerUsePreset != null,
}, DshJson.Options));

app.MapPost("/api/mcp", async (HttpRequest req) => {
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  string name = body["name"]?.GetValue<string>()?.Trim() ?? "";
  string commandLine = body["command"]?.GetValue<string>() ?? "";
  if (name.Length == 0 || commandLine.Length == 0)
    return Results.Json(new JsonObject { ["error"] = "name and command are required" }, statusCode: 400);
  List<string> words = MCPHub.SplitCommandLine(commandLine);
  if (words.Count == 0) return Results.Json(new JsonObject { ["error"] = "empty command" }, statusCode: 400);
  MCPHub.Shared.Upsert(new MCPServerConfig(name, words[0], words.Skip(1).ToList()));
  return Results.Json(Ok(), DshJson.Options);
});

app.MapDelete("/api/mcp/{name}", (string name) => { MCPHub.Shared.Remove(name); return Results.Json(Ok(), DshJson.Options); });

app.MapPost("/api/mcp/{name}/restart", (string name) => { MCPHub.Shared.Restart(name); return Results.Json(Ok(), DshJson.Options); });

app.MapPost("/api/mcp/{name}/toggle", (string name, JsonObject body) => {
  MCPServerConfig? cfg = MCPHub.Shared.Configs.FirstOrDefault(c => c.Name == name);
  if (cfg == null) return Results.Json(new JsonObject { ["error"] = "no such server" }, statusCode: 404);
  cfg.Enabled = body["enabled"]?.GetValue<bool>() ?? false;
  MCPHub.Shared.Upsert(cfg);
  return Results.Json(Ok(), DshJson.Options);
});

app.MapPost("/api/mcp/computer-use", () => {
  if (MCPHub.ComputerUsePreset is { } preset && !MCPHub.Shared.Configs.Any(c => c.Command == preset.Command))
    MCPHub.Shared.Upsert(preset);
  return Results.Json(Ok(), DshJson.Options);
});

app.MapGet("/api/automations", () => Results.Json(new JsonObject {
  ["tasks"] = new JsonArray(Scheduler.Shared.Tasks.Select(t => (JsonNode?)AutomationJson(t)).ToArray()),
}, DshJson.Options));

app.MapPost("/api/automations", async (HttpRequest req) => {
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  try {
    Schedule schedule = ParseSchedule(body["schedule"] as JsonObject ?? new JsonObject());
    AutomationTask t = Scheduler.Shared.Add(
        body["title"]?.GetValue<string>() ?? "",
        body["prompt"]?.GetValue<string>() ?? "",
        body["workspace"]?.GetValue<string>() ?? Settings.Shared.Workspace,
        schedule);
    return Results.Json(AutomationJson(t), DshJson.Options);
  } catch (Exception ex) { return Results.Json(new JsonObject { ["error"] = ex.Message }, statusCode: 400); }
});

static Schedule ParseSchedule(JsonObject o) {
  if (o["interval"] is JsonObject iv) return new Schedule.Interval(iv["seconds"]?.GetValue<int>() ?? 60);
  if (o["daily"] is JsonObject d)
    return new Schedule.Daily(d["hour"]?.GetValue<int>() ?? 0, d["minute"]?.GetValue<int>() ?? 0, d["tz"]?.GetValue<string>() ?? TimeZoneInfo.Local.Id);
  if (o["weekly"] is JsonObject w)
    return new Schedule.Weekly(w["weekday"]?.GetValue<int>() ?? 1, w["hour"]?.GetValue<int>() ?? 0, w["minute"]?.GetValue<int>() ?? 0, w["tz"]?.GetValue<string>() ?? TimeZoneInfo.Local.Id);
  if (o["once"] is JsonObject on)
    return new Schedule.Once(DshJson.DateTimeOffsetConverter.GetDateTimeOffset(on["at"]?.GetValue<string>() ?? ""));
  throw new ArgumentException("invalid schedule");
}

app.MapDelete("/api/automations/{id}", (string id) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  bool ok = Scheduler.Shared.Remove(g);
  return Results.Json(new JsonObject { ["ok"] = ok }, DshJson.Options);
});

app.MapPost("/api/automations/{id}/toggle", (string id, JsonObject body) => {
  if (!Guid.TryParse(id, out Guid g)) return BadId();
  Scheduler.Shared.SetEnabled(g, body["enabled"]?.GetValue<bool>() ?? false);
  return Results.Json(Ok(), DshJson.Options);
});

app.MapPost("/api/attachments", async (HttpRequest req) => {
  JsonObject body = await JsonNode.ParseAsync(req.Body) as JsonObject ?? new JsonObject();
  string? sessionId = body["sessionId"]?.GetValue<string>();
  if (!Guid.TryParse(sessionId, out Guid g)) return BadId();
  Session s = AgentService.Shared.GetSession(g);
  List<string> paths = (body["paths"] as JsonArray ?? new JsonArray()).Select(p => p?.GetValue<string>() ?? "").ToList();
  List<string> resolved = new List<string>();
  foreach (string? p in paths) {
    try {
      string r = ToolContext.ResolveChecked(p, s.Workspace);
      if (File.Exists(r) && new FileInfo(r).Length <= 50_000_000) resolved.Add(r);
    } catch { }
  }
  List<Attachment> atts = await Extract.Attachments(resolved);
  return Results.Json(new JsonObject {
    ["attachments"] = new JsonArray(atts.Select(a => (JsonNode?)new JsonObject {
      ["id"] = U(a.Id),
      ["path"] = a.Path,
      ["name"] = a.Name,
      ["kind"] = a.Kind,
      ["extractedText"] = a.ExtractedText,
    }).ToArray()),
  }, DshJson.Options);
});

app.MapGet("/", () => Results.Redirect("/Index"));

app.Run();
