using System.Diagnostics;
using System.Text;
using System.Text.Json.Nodes;

namespace Dsh;

public sealed class MCPServerConfig : IEquatable<MCPServerConfig> {
  public string Name { get; set; }
  public string Command { get; set; }
  public List<string> Args { get; set; }
  public Dictionary<string, string> Env { get; set; }
  public bool Enabled { get; set; }

  public MCPServerConfig(string name, string command, List<string>? args = null,
      Dictionary<string, string>? env = null, bool enabled = true) {
    Name = name;
    Command = command;
    Args = args ?? new List<string>();
    Env = env ?? new Dictionary<string, string>();
    Enabled = enabled;
  }

  public static MCPServerConfig? FromJson(string name, JsonObject o) {
    string? command = o.Str("command");
    if (command == null || command.Length == 0) return null;
    List<string> args = new();
    if (o.Arr("args") is { } arr) {
      args = new List<string>();
      foreach (JsonNode? el in arr) {
        if (el is JsonValue jv && jv.TryGetValue<string>(out string? s)) args.Add(s);
        else { args = new List<string>(); break; }
      }
    }
    Dictionary<string, string> env = new Dictionary<string, string>();
    if (o.Obj("env") is { } e)
      foreach (KeyValuePair<string, JsonNode?> kv in e)
        if (kv.Value is JsonValue jv && jv.TryGetValue<string>(out string? s))
          env[kv.Key] = s;
    return new MCPServerConfig(name, command, args, env, enabled: !o.Bool("disabled"));
  }

  public JsonObject ToJson() {
    JsonObject o = new JsonObject {
      ["command"] = Command,
      ["args"] = new JsonArray(Args.Select(a => (JsonNode?)JsonValue.Create(a)).ToArray()),
    };
    if (Env.Count > 0) {
      JsonObject env = new JsonObject();
      foreach (KeyValuePair<string, string> kv in Env) env[kv.Key] = kv.Value;
      o["env"] = env;
    }
    if (!Enabled) o["disabled"] = true;
    return o;
  }

  public bool Equals(MCPServerConfig? other) =>
      other != null && Name == other.Name && Command == other.Command && Enabled == other.Enabled
      && Args.SequenceEqual(other.Args)
      && Env.OrderBy(kv => kv.Key, StringComparer.Ordinal).SequenceEqual(other.Env.OrderBy(kv => kv.Key, StringComparer.Ordinal));
  public override bool Equals(object? obj) => Equals(obj as MCPServerConfig);
  public override int GetHashCode() => HashCode.Combine(Name, Command, Enabled);
}

public sealed class MCPTool {
  public string Name { get; set; }
  public string Description { get; set; }
  public JsonObject InputSchema { get; set; }
  public bool ReadOnly { get; set; }

  public MCPTool(string name, string description, JsonObject inputSchema, bool readOnly) {
    Name = name; Description = description; InputSchema = inputSchema; ReadOnly = readOnly;
  }
}

public class MCPError : Exception {
  private MCPError(string message) : base(message) { }
  public static MCPError NotRunning(string s) => new($"MCP server {s} isn't running");
  public static MCPError Timeout(string s) => new($"MCP request timed out: {s}");
  public static MCPError Server(string s) => new(s);
  public static MCPError ProtocolError(string s) => new($"MCP protocol error: {s}");
}

public sealed class MCPConnection {
  public abstract record ConnState {
    public sealed record Stopped() : ConnState;
    public sealed record Starting() : ConnState;
    public sealed record Ready() : ConnState;
    public sealed record Failed(string Message) : ConnState;
  }

  public MCPServerConfig Config { get; }
  public ConnState State { get; private set; } = new ConnState.Stopped();
  public List<MCPTool> Tools { get; private set; } = new();
  public string ServerName { get; private set; } = "";
  public List<string> StderrTail { get; private set; } = new();
  public event Action? OnChange;

  private Process? _process;
  private Stream? _input;
  private readonly List<byte> _buffer = new();
  private readonly Dictionary<long, TaskCompletionSource<JsonObject>> _pending = new();
  private long _nextID = 1;
  private readonly object _lock = new();
  private readonly object _writeLock = new();

  public MCPConnection(MCPServerConfig config) { Config = config; }

  private T Locked<T>(Func<T> body) { lock (_lock) return body(); }
  private void Locked(Action body) { lock (_lock) body(); }

  public async Task Start() {
    bool idle = Locked(() => State is ConnState.Stopped or ConnState.Failed);
    if (!idle) return;
    SetState(new ConnState.Starting());
    try {
      Launch();
      JsonObject info = await Request("initialize", new JsonObject {
        ["protocolVersion"] = "2025-06-18",
        ["capabilities"] = new JsonObject(),
        ["clientInfo"] = new JsonObject { ["name"] = "dsh-proper", ["version"] = "0.2" },
      }, 30);
      Locked(() => ServerName = info.Obj("serverInfo")?.Str("name") ?? Config.Name);
      Notify("notifications/initialized");
      await RefreshTools();
      SetState(new ConnState.Ready());
    } catch (Exception e) {
      string tail = Locked(() => string.Join(" ", StderrTail.Skip(Math.Max(0, StderrTail.Count - 3))));
      Stop(new ConnState.Failed(e.Message + (tail.Length == 0 ? "" : " — " + tail)));
    }
  }

  public void Stop(ConnState? finalState = null) {
    Process? proc;
    List<TaskCompletionSource<JsonObject>> waiting;
    lock (_lock) {
      proc = _process;
      waiting = _pending.Values.ToList();
      _process = null; _input = null; _pending.Clear(); Tools = new List<MCPTool>();
    }
    if (proc != null && IsRunning(proc)) Shell.KillTree(proc, grace: 1);
    foreach (TaskCompletionSource<JsonObject> w in waiting) w.TrySetException(MCPError.NotRunning(Config.Name));
    SetState(finalState ?? new ConnState.Stopped());
  }

  private static bool IsRunning(Process p) {
    try { return !p.HasExited; } catch { return false; }
  }

  public async Task<JsonObject> Call(string tool, JsonObject arguments, double timeout = 120) {
    if (!Locked(() => State is ConnState.Ready)) throw MCPError.NotRunning(Config.Name);
    return await Request("tools/call", new JsonObject {
      ["name"] = tool,
      ["arguments"] = arguments.DeepClone() as JsonObject ?? new JsonObject(),
    }, timeout);
  }

  private async Task RefreshTools() {
    List<MCPTool> all = new List<MCPTool>();
    string? cursor = null;
    do {
      JsonObject prms = new JsonObject();
      if (cursor != null) prms["cursor"] = cursor;
      JsonObject page = await Request("tools/list", prms, 30);
      foreach (JsonNode? t in page.Arr("tools") ?? new JsonArray()) {
        if (t is not JsonObject to) continue;
        string? name = to.Str("name");
        if (name == null) continue;
        JsonObject schema = to.Obj("inputSchema") ?? new JsonObject();
        schema.Remove("$schema");
        if (schema["type"] is null) schema["type"] = "object";
        if (schema["properties"] is null) schema["properties"] = new JsonObject();
        bool readOnly = to.Obj("annotations")?.Bool("readOnlyHint") ?? false;
        all.Add(new MCPTool(name, to.Str("description") ?? "", schema, readOnly));
      }
      cursor = page.Str("nextCursor");
    } while (cursor != null && all.Count < 1000);
    Locked(() => Tools = all);
    OnChange?.Invoke();
  }

  private void Launch() {
    string exe = MCPHub.ResolveExecutable(Config.Command)
        ?? throw MCPError.Server($"command not found: {Config.Command}");
    ProcessStartInfo psi = new ProcessStartInfo {
      FileName = exe,
      UseShellExecute = false,
      RedirectStandardInput = true,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
    };
    foreach (string a in Config.Args) psi.ArgumentList.Add(a);
    psi.Environment.Clear();
    Dictionary<string, string> env = Shell.SanitizedEnvironment();
    env["PATH"] = string.Join(":", MCPHub.SearchPath);
    foreach (KeyValuePair<string, string> kv in Config.Env) env[kv.Key] = kv.Value;
    foreach (KeyValuePair<string, string> kv in env) psi.Environment[kv.Key] = kv.Value;
    Process p = new Process { StartInfo = psi, EnableRaisingEvents = true };
    p.Exited += (_, _) => {
      int code = 0;
      try { code = p.ExitCode; } catch { }
      if (Locked(() => ReferenceEquals(_process, p)))
        Stop(new ConnState.Failed($"server exited ({code})"));
    };
    p.Start();
    Stream outStream = p.StandardOutput.BaseStream;
    _ = Task.Run(async () => {
      byte[] buf = new byte[65_536];
      try {
        int n;
        while ((n = await outStream.ReadAsync(buf)) > 0) Receive(buf.AsSpan(0, n).ToArray());
      } catch { }
    });
    Stream errStream = p.StandardError.BaseStream;
    _ = Task.Run(async () => {
      byte[] buf = new byte[65_536];
      try {
        int n;
        while ((n = await errStream.ReadAsync(buf)) > 0) {
          List<string> lines = DshIO.SplitNewlineLines(Encoding.UTF8.GetString(buf, 0, n));
          Locked(() => {
            StderrTail.AddRange(lines);
            if (StderrTail.Count > 20) StderrTail.RemoveRange(0, StderrTail.Count - 20);
          });
        }
      } catch { }
    });
    lock (_lock) { _process = p; _input = p.StandardInput.BaseStream; }
  }

  private void Receive(byte[] data) {
    List<JsonObject> messages = new List<JsonObject>();
    lock (_lock) {
      _buffer.AddRange(data);
      int nl;
      while ((nl = _buffer.IndexOf(0x0A)) >= 0) {
        byte[] line = _buffer.GetRange(0, nl).ToArray();
        _buffer.RemoveRange(0, nl + 1);
        if (Json.Parse(Encoding.UTF8.GetString(line)) is JsonObject o) messages.Add(o);
      }
    }
    foreach (JsonObject m in messages) Handle(m);
  }

  private void Handle(JsonObject m) {
    if (m.Str("method") is string method) {
      if (m.TryGetPropertyValue("id", out JsonNode? idNode) && idNode != null) {
        if (method == "ping")
          Send(new JsonObject { ["jsonrpc"] = "2.0", ["id"] = idNode.DeepClone(), ["result"] = new JsonObject() });
        else
          Send(new JsonObject {
            ["jsonrpc"] = "2.0",
            ["id"] = idNode.DeepClone(),
            ["error"] = new JsonObject { ["code"] = -32601, ["message"] = "Method not found" },
          });
      } else if (method == "notifications/tools/list_changed") {
        _ = Task.Run(async () => { try { await RefreshTools(); } catch { } });
      }
      return;
    }
    long? id = null;
    if (m.TryGetPropertyValue("id", out JsonNode? idv) && idv is JsonValue jv) {
      if (jv.TryGetValue<long>(out long l)) id = l;
      else if (jv.TryGetValue<int>(out int i)) id = i;
    }
    if (id == null) return;
    TaskCompletionSource<JsonObject>? done = Locked(() => _pending.Remove(id.Value, out TaskCompletionSource<JsonObject>? t) ? t : null);
    if (m.Obj("error") is { } err)
      done?.TrySetException(MCPError.Server(err.Str("message") ?? $"error {err["code"]}"));
    else
      done?.TrySetResult(m.Obj("result") ?? new JsonObject());
  }

  private async Task<JsonObject> Request(string method, JsonObject prms, double timeout) {
    TaskCompletionSource<JsonObject> tcs = new TaskCompletionSource<JsonObject>(TaskCreationOptions.RunContinuationsAsynchronously);
    long id = Locked(() => {
      long i = _nextID++;
      _pending[i] = tcs;
      return i;
    });
    if (!Send(new JsonObject {
      ["jsonrpc"] = "2.0",
      ["id"] = id,
      ["method"] = method,
      ["params"] = prms.DeepClone() as JsonObject ?? new JsonObject(),
    })) {
      Locked(() => _pending.Remove(id));
      throw MCPError.NotRunning(Config.Name);
    }
    _ = Task.Delay(TimeSpan.FromSeconds(timeout)).ContinueWith(_ => {
      TaskCompletionSource<JsonObject>? done = Locked(() => _pending.Remove(id, out TaskCompletionSource<JsonObject>? t) ? t : null);
      if (done != null) {
        Notify("notifications/cancelled", new JsonObject { ["requestId"] = id, ["reason"] = "timeout" });
        done.TrySetException(MCPError.Timeout($"{Config.Name} {method}"));
      }
    });
    return await tcs.Task;
  }

  private void Notify(string method, JsonObject? prms = null) {
    JsonObject m = new JsonObject { ["jsonrpc"] = "2.0", ["method"] = method };
    if (prms != null) m["params"] = prms;
    Send(m);
  }

  private bool Send(JsonObject message) {
    byte[] data;
    try { data = Encoding.UTF8.GetBytes(Json.Compact(message) + "\n"); } catch { return false; }
    Stream? h = Locked(() => _input);
    if (h == null) return false;
    try {
      lock (_writeLock) { h.Write(data, 0, data.Length); h.Flush(); }
      return true;
    } catch { return false; }
  }

  private void SetState(ConnState s) {
    Locked(() => State = s);
    OnChange?.Invoke();
  }
}

public sealed class MCPHub {
  public static readonly MCPHub Shared = new();
  private readonly object _lock = new();
  private readonly Dictionary<string, MCPConnection> _connections = new();
  public List<MCPServerConfig> Configs { get; private set; }

  public const string McpChangedNotification = "dsh.mcpChanged";
  public event Action? Changed;

  public static string ConfigFile => Settings.McpFile;

  private MCPHub() { Configs = LoadConfigs(); }

  public static List<MCPServerConfig> LoadConfigs() {
    try {
      if (!File.Exists(ConfigFile)) return new List<MCPServerConfig>();
      if (Json.Parse(File.ReadAllText(ConfigFile)) is not JsonObject root) return new List<MCPServerConfig>();
      JsonObject? servers = root.Obj("mcpServers");
      if (servers == null) return new List<MCPServerConfig>();
      return servers
          .Select(kv => (kv.Value as JsonObject) is { } o ? MCPServerConfig.FromJson(kv.Key, o) : null)
          .Where(c => c != null).Cast<MCPServerConfig>()
          .OrderBy(c => c.Name, StringComparer.Ordinal).ToList();
    } catch { return new List<MCPServerConfig>(); }
  }

  private void SaveConfigs() {
    JsonObject servers = new JsonObject();
    foreach (MCPServerConfig c in Configs) servers[c.Name] = c.ToJson();
    try {
      DshIO.WriteAtomic(ConfigFile, System.Text.Encoding.UTF8.GetBytes(
          Json.String(new JsonObject { ["mcpServers"] = servers })));
    } catch { }
  }

  public void Upsert(MCPServerConfig config) {
    MCPConnection? old = null;
    lock (_lock) {
      Configs.RemoveAll(c => c.Name == config.Name);
      Configs.Add(config);
      Configs.Sort((a, b) => string.CompareOrdinal(a.Name, b.Name));
      if (_connections.Remove(config.Name, out MCPConnection? o)) old = o;
    }
    old?.Stop();
    SaveConfigs();
    if (config.Enabled) StartServer(config);
    else ChangedNow();
  }

  public void Remove(string name) {
    MCPConnection? old = null;
    lock (_lock) {
      Configs.RemoveAll(c => c.Name == name);
      if (_connections.Remove(name, out MCPConnection? o)) old = o;
    }
    old?.Stop();
    SaveConfigs();
    ChangedNow();
  }

  public void StartEnabled() => Configs.Where(c => c.Enabled).ToList().ForEach(StartServer);

  public void StopAll() {
    List<MCPConnection> all;
    lock (_lock) { all = _connections.Values.ToList(); _connections.Clear(); }
    foreach (MCPConnection c in all) c.Stop();
  }

  public void Restart(string name) {
    MCPServerConfig? c = Configs.FirstOrDefault(c => c.Name == name);
    if (c != null) Upsert(c);
  }

  private void StartServer(MCPServerConfig config) {
    MCPConnection conn = new MCPConnection(config);
    conn.OnChange += () => ChangedNow();
    lock (_lock) _connections[config.Name] = conn;
    _ = Task.Run(() => conn.Start());
  }

  public MCPConnection? Connection(string name) {
    lock (_lock) return _connections.TryGetValue(name, out MCPConnection? c) ? c : null;
  }

  private void ChangedNow() {
    RebuildRoutes();
    Changed?.Invoke();
  }

  private abstract record Route {
    public sealed record Tool(string Server, string ToolName) : Route;
    public sealed record Describe(string Server) : Route;
    public sealed record Call(string Server) : Route;
  }
  private Dictionary<string, Route> _routes = new();

  public static int DirectBudget = 20_000;

  public static int SchemaSize(List<MCPTool> tools) =>
      tools.Sum(t => Graphemes.Count(Json.Compact(t.InputSchema)) + Graphemes.Count(t.Description) + Graphemes.Count(t.Name));

  private List<(string, MCPConnection)> ReadyConnections() {
    List<KeyValuePair<string, MCPConnection>> conns;
    lock (_lock) conns = _connections.ToList();
    return conns
        .Where(kv => kv.Value.State is MCPConnection.ConnState.Ready)
        .OrderBy(kv => kv.Key, StringComparer.Ordinal)
        .Select(kv => (kv.Key, kv.Value))
        .ToList();
  }

  private void RebuildRoutes() {
    Dictionary<string, Route> r = new Dictionary<string, Route>();
    foreach ((string? server, MCPConnection? c) in ReadyConnections()) {
      if (CachedSchemaSize(c.Tools) > DirectBudget) {
        r[ExposedName(server, "describe")] = new Route.Describe(server);
        r[ExposedName(server, "call")] = new Route.Call(server);
      } else {
        foreach (MCPTool t in c.Tools)
          r[ExposedName(server, t.Name)] = new Route.Tool(server, t.Name);
      }
    }
    lock (_lock) _routes = r;
  }

  private readonly System.Runtime.CompilerServices.ConditionalWeakTable<List<MCPTool>, object> _schemaSizes = new();

  public int CachedSchemaSize(List<MCPTool> tools) {
    if (_schemaSizes.TryGetValue(tools, out object? cached)) return (int)cached;
    int size = SchemaSize(tools);
    _schemaSizes.AddOrUpdate(tools, size);
    return size;
  }

  public List<ToolSpec> ToolSpecs() {
    return ReadyConnections().SelectMany(pair => {
      (string? server, MCPConnection? c) = pair;
      List<MCPTool> tools = c.Tools;
      if (CachedSchemaSize(tools) <= DirectBudget) {
        return tools.Select(t => new ToolSpec {
          Name = ExposedName(server, t.Name),
          Description = $"[{server}] " + t.Description,
          Parameters = t.InputSchema,
        }).ToList();
      }
      string catalog = string.Join("\n", tools.Select(t => $"- {t.Name}: {Summary(t.Description)}"));
      return new List<ToolSpec> {
        new() {
          Name = ExposedName(server, "describe"),
          Description = $"[{server}] Get the full input schemas of {server} tools before calling them. Available tools:\n{catalog}",
          Parameters = new JsonObject {
            ["type"] = "object",
            ["properties"] = new JsonObject {
              ["tools"] = new JsonObject {
                ["type"] = "array",
                ["items"] = new JsonObject { ["type"] = "string" },
                ["description"] = "Tool names (up to 10)",
              },
            },
            ["required"] = new JsonArray("tools"),
          },
        },
        new() {
          Name = ExposedName(server, "call"),
          Description = $"[{server}] Call one {server} tool. Use describe first to learn its arguments.",
          Parameters = new JsonObject {
            ["type"] = "object",
            ["properties"] = new JsonObject {
              ["tool"] = new JsonObject { ["type"] = "string" },
              ["arguments"] = new JsonObject { ["type"] = "object" },
            },
            ["required"] = new JsonArray("tool"),
          },
        },
      };
    }).ToList();
  }

  public static string Summary(string description) {
    string line = DshIO.SplitNewlineLines(description).FirstOrDefault() ?? "";
    string sentence = line.Split('.', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? line;
    return Graphemes.Count(sentence) > 90 ? Graphemes.Prefix(sentence, 87) + "…" : sentence;
  }

  public bool Owns(string exposed) => LookupRoute(exposed) != null;

  private (string Server, string Tool)? Target(string exposed, JsonObject arguments) {
    switch (LookupRoute(exposed)) {
      case Route.Tool t: return (t.Server, t.ToolName);
      case Route.Call c: return arguments.Str("tool") is string tn ? (c.Server, tn) : null;
      default: return null;
    }
  }

  public ToolCategory Category(string exposed, JsonObject arguments) {
    if (LookupRoute(exposed) is Route.Describe) return ToolCategory.Read;
    (string Server, string Tool)? target = Target(exposed, arguments);
    if (target != null && Connection(target.Value.Server)?.Tools.FirstOrDefault(t => t.Name == target.Value.Tool) is { } t)
      return t.ReadOnly ? ToolCategory.Read : ToolCategory.Shell;
    return ToolCategory.Shell;
  }

  public string? DisplayName(string exposed, JsonObject arguments) {
    if (LookupRoute(exposed) is Route.Describe d) return $"{d.Server} · describe";
    return Target(exposed, arguments) is { } t ? $"{t.Server} · {t.Tool}" : null;
  }

  public async Task<string> Call(string exposed, JsonObject arguments) {
    if (LookupRoute(exposed) is Route.Describe d) {
      List<string> names = (arguments.Arr("tools") is { } arr
          ? arr.Where(v => v is JsonValue jv && jv.TryGetValue<string>(out _)).Select(v => v!.GetValue<string>()).ToList()
          : new List<string>()).Take(10).ToList();
      List<MCPTool> tools = Connection(d.Server)?.Tools.Where(t => names.Contains(t.Name)).ToList() ?? new List<MCPTool>();
      if (tools.Count == 0)
        throw ToolError.Failed($"no such {d.Server} tools: {string.Join(", ", names)}");
      return Json.Compact(new JsonArray(tools.Select(t => (JsonNode?)new JsonObject {
        ["name"] = t.Name,
        ["description"] = t.Description,
        ["inputSchema"] = t.InputSchema.DeepClone(),
      }).ToArray()));
    }
    (string Server, string Tool)? target = Target(exposed, arguments);
    MCPConnection? conn = target != null ? Connection(target.Value.Server) : null;
    if (target == null || conn == null)
      throw ToolError.Failed($"MCP tool unavailable: {exposed}");
    if (!conn.Tools.Any(t => t.Name == target.Value.Tool))
      throw ToolError.Failed($"{target.Value.Server} has no tool {target.Value.Tool}");
    JsonObject args = LookupRoute(exposed) is Route.Call
        ? (arguments.Obj("arguments") ?? new JsonObject())
        : arguments;
    JsonObject result = await conn.Call(target.Value.Tool, args);
    string text = Render(result);
    if (result.Bool("isError")) throw ToolError.Failed(text);
    return text;
  }

  private Route? LookupRoute(string exposed) {
    lock (_lock) return _routes.TryGetValue(exposed, out Route? r) ? r : null;
  }

  public static string ExposedName(string server, string tool) {
    static string Clean(string s) => new(s.Select(c =>
        c < 128 && (char.IsAsciiLetterOrDigit(c) || c == '_' || c == '-') ? c : '_').ToArray());
    string name = $"mcp__{Clean(server)}__{Clean(tool)}";
    if (name.Length <= 64) return name;
    uint h = 2166136261;
    foreach (byte b in Encoding.UTF8.GetBytes(name)) h = (h ^ b) * 16777619;
    return name.Substring(0, 55) + "_" + h.ToString("x8");
  }

  public static string Render(JsonObject result) {
    List<string> parts = new List<string>();
    foreach (JsonNode? item in result.Arr("content") ?? new JsonArray()) {
      if (item is not JsonObject it) continue;
      switch (it.Str("type")) {
        case "text":
          parts.Add(it.Str("text") ?? "");
          break;
        case "image":
          if (it.Str("data") is string b64) {
            byte[]? data = null;
            try { data = Convert.FromBase64String(b64); } catch { }
            if (data != null) {
              string ext = it.Str("mimeType")?.Split('/').LastOrDefault() ?? "png";
              string dir = Path.Combine(Path.GetTempPath(), "dsh-mcp");
              try { Directory.CreateDirectory(dir); } catch { }
              string url = Path.Combine(dir, $"{Guid.NewGuid().ToString("D").ToUpperInvariant()}.{ext}");
              try {
                File.WriteAllBytes(url, data);
                parts.Add($"[image saved to {url}]");
              } catch { }
            }
          }
          break;
        case "resource":
          JsonObject r = it.Obj("resource") ?? new JsonObject();
          parts.Add(r.Str("text") ?? $"[resource {r.Str("uri") ?? ""}]");
          break;
        case "resource_link":
          parts.Add($"[resource {it.Str("uri") ?? ""}]");
          break;
      }
    }
    if (parts.Count == 0 && result.TryGetPropertyValue("structuredContent", out JsonNode? sc) && sc != null)
      parts.Add(Json.Compact(sc));
    string text = string.Join("\n", parts);
    if (Graphemes.Count(text) > 60_000) text = Graphemes.Prefix(text, 60_000) + "\n(truncated)";
    return text.Length == 0 ? "(no output)" : text;
  }

  private static readonly Lazy<IReadOnlyList<string>> _searchPath = new(ComputeSearchPath);

  public static IReadOnlyList<string> SearchPath => _searchPath.Value;

  private static IReadOnlyList<string> ComputeSearchPath() {
    List<string> dirs = new List<string>();
    try {
      Shell.ProcessResult result = Shell.Capture("/bin/zsh", new[] { "-lc", "printf %s \"$PATH\"" }, timeout: 10);
      dirs.AddRange(result.Stdout.Split(':'));
    } catch { }
    string envPath = Environment.GetEnvironmentVariable("PATH") ?? "";
    dirs.AddRange(envPath.Split(':'));
    string home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    dirs.AddRange(new[] {
      $"{home}/.local/bin", "/opt/homebrew/bin", "/usr/local/bin", $"{home}/.cargo/bin",
      $"{home}/.bun/bin", "/usr/bin", "/bin", "/usr/sbin", "/sbin",
    });
    HashSet<string> seen = new HashSet<string>();
    return dirs.Where(d => d.Length > 0 && seen.Add(d)).ToList();
  }

  public static string? ResolveExecutable(string command) {
    string expanded = command.ExpandingTilde();
    if (expanded.Contains('/'))
      return DshIO.IsExecutableFile(expanded) ? expanded : null;
    foreach (string dir in SearchPath) {
      string path = Path.Combine(dir, expanded);
      if (DshIO.IsExecutableFile(path)) return path;
    }
    return null;
  }

  public static List<string> SplitCommandLine(string line) {
    List<string> words = new List<string>();
    StringBuilder current = new StringBuilder();
    char? quote = null;
    bool inWord = false;
    foreach (char ch in line) {
      if (quote is char q) {
        if (ch == q) quote = null;
        else current.Append(ch);
      } else if (ch == '"' || ch == '\'') { quote = ch; inWord = true; } else if (ch == ' ' || ch == '\t') {
        if (inWord) { words.Add(current.ToString()); current.Clear(); inWord = false; }
      } else { current.Append(ch); inWord = true; }
    }
    if (inWord) words.Add(current.ToString());
    return words;
  }

  public static MCPServerConfig? ComputerUsePreset =>
      ResolveExecutable("cua-driver") is string p
          ? new MCPServerConfig("computer", p, new List<string> { "mcp" })
          : null;
}
