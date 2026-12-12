using System.Text;
using System.Text.Json.Nodes;

namespace Dsh;

public sealed class PluginEngine {
  public static readonly PluginEngine Shared = new();

  private List<PluginRecord> _records = new();
  public List<PluginRecord> Records => WithRegistry(() => _records.ToList());
  private readonly Dictionary<string, JSRuntime> _jsRuntimes = new();
  private readonly Dictionary<string, (string Dir, string Bin)> _nativeTools = new();
  private readonly Dictionary<string, string> _jsTools = new();
  private readonly Dictionary<string, ToolSpec> _toolSpecs = new();
  private readonly List<(string Plugin, string Name, string Template)> _commands = new();
  private readonly List<(string Plugin, string Name, string Markdown)> _skills = new();
  private readonly object _registryLock = new();
  private T WithRegistry<T>(Func<T> body) { lock (_registryLock) return body(); }
  private void WithRegistry(Action body) { lock (_registryLock) body(); }

  public static string? Confined(string dir, string rel) {
    if (rel.StartsWith("~", StringComparison.Ordinal)) return null;
    try { return ToolContext.ResolveChecked(rel, within: dir); } catch { return null; }
  }

  public event Action? Changed;

  private PluginEngine() { Reload(); }

  public void Reload() {
    List<PluginRecord> found = Discover();
    WithRegistry(() => {
      foreach (JSRuntime rt in _jsRuntimes.Values) rt.Dispose();
      _jsRuntimes.Clear(); _nativeTools.Clear(); _jsTools.Clear();
      _toolSpecs.Clear(); _commands.Clear(); _skills.Clear();
      _records = found;
      foreach (PluginRecord r in _records) {
        if (r.Enabled && r.Broken == null) {
          switch (r.Kind) {
            case PluginKind.Js: LoadJS(r); break;
            case PluginKind.Native: IndexNative(r); break;
            case PluginKind.Manifest: IndexManifest(r); break;
          }
        }
      }
    });
    Changed?.Invoke();
  }

  public List<PluginRecord> Discover() {
    List<string> dirs;
    try { dirs = Directory.EnumerateDirectories(Settings.PluginsDir).ToList(); } catch { return new List<PluginRecord>(); }
    List<PluginRecord> outp = new List<PluginRecord>();
    foreach (string d in dirs) {
      string id = Path.GetFileName(d);
      JsonObject? m = null;
      try {
        string manifestPath = Path.Combine(d, "plugin.json");
        if (File.Exists(manifestPath))
          m = Json.Parse(File.ReadAllText(manifestPath)) as JsonObject;
      } catch { }
      if (m == null) {
        if (File.Exists(Path.Combine(d, "index.js")) || File.Exists(Path.Combine(d, "package.json")))
          outp.Add(new PluginRecord { Id = id, Name = id, Kind = PluginKind.Js });
        continue;
      }
      string kindStr = m.Str("kind") ?? "js";
      PluginKind kind = Enum.TryParse<PluginKind>(kindStr, ignoreCase: true, out PluginKind k) ? k : PluginKind.Js;
      PluginRecord rec = new PluginRecord {
        Id = id,
        Name = m.Str("name") ?? id,
        Version = m.Str("version") ?? "",
        Desc = m.Str("description") ?? "",
        Kind = kind,
      };
      rec.Enabled = m.Bool("enabled");
      outp.Add(rec);
    }
    return outp.OrderBy(r => r.Name, StringComparer.Ordinal).ToList();
  }

  private static JsonObject Manifest(string id) {
    try {
      string u = Path.Combine(Settings.PluginsDir, id, "plugin.json");
      if (File.Exists(u)) return Json.Parse(File.ReadAllText(u)) as JsonObject ?? new JsonObject();
    } catch { }
    return new JsonObject();
  }

  private void IndexManifest(PluginRecord r) {
    JsonObject m = Manifest(r.Id);
    foreach (JsonNode? c in m.Arr("commands") ?? new JsonArray())
      if (c is JsonObject co && co.Str("name") is string n && co.Str("template") is string t)
        _commands.Add((r.Id, n, t));
    string pluginDir = Path.Combine(Settings.PluginsDir, r.Id);
    foreach (JsonNode? s in m.Arr("skills") ?? new JsonArray()) {
      if (s is not JsonObject so) continue;
      if (so.Str("name") is not string n) continue;
      string md = so.Str("content") ?? "";
      if (so.Str("file") is string f && Confined(pluginDir, f) is string u)
        md = DshIO.ReadAllTextStrict(u) ?? md;
      if (md.Length != 0) _skills.Add((r.Id, n, md));
    }
  }

  private void IndexNative(PluginRecord r) {
    JsonObject m = Manifest(r.Id);
    string dir = Path.Combine(Settings.PluginsDir, r.Id);
    string? bin = m.Str("binary");
    string? binPath = bin != null ? Confined(dir, bin) : null;
    if (binPath == null || !DshIO.IsExecutableFile(binPath)) {
      MarkBroken(r.Id, "native binary missing");
      return;
    }
    foreach (JsonNode? t in m.Arr("tools") ?? new JsonArray()) {
      if (t is not JsonObject to) continue;
      if (to.Str("name") is not string n) continue;
      if (IsBuiltinTool(n) || _nativeTools.ContainsKey(n) || _jsTools.ContainsKey(n)) continue;
      _nativeTools[n] = (dir, bin!);
      _toolSpecs[n] = new ToolSpec {
        Name = n,
        Description = to.Str("description") ?? "",
        Parameters = to.Obj("parameters") ?? DefaultParameters(),
      };
    }
    foreach (JsonNode? c in m.Arr("commands") ?? new JsonArray())
      if (c is JsonObject co && co.Str("name") is string n && co.Str("template") is string t)
        _commands.Add((r.Id, n, t));
  }

  private static JsonObject DefaultParameters() => new() { ["type"] = "object", ["properties"] = new JsonObject() };

  private static async Task<string> RunNative(string tool, string dir, string bin, JsonObject args) {
    string binPath = Confined(dir, bin) ?? throw ToolError.Failed("plugin binary escapes plugin dir");
    SandboxPolicy policy = SandboxPolicy.Current(Settings.Shared.Workspace, extraRoots: new[] { dir });
    if (policy.IsConfined && !SandboxPolicy.IsAvailable) throw ToolError.Failed(SandboxPolicy.UnavailableMessage);
    (string? exe, List<string>? argv) = policy.Wrap(binPath, new[] { tool });
    Shell.ProcessResult result = await Shell.CaptureAsync(exe, argv, timeout: 30,
        input: Encoding.UTF8.GetBytes(Json.Compact(args)));
    if (result.TimedOut) throw ToolError.Failed("plugin exceeded 30s");
    if (result.Status != 0)
      throw ToolError.Failed($"plugin exited {result.Status}: {Graphemes.Prefix(result.Stderr, 500)}");
    return Graphemes.Prefix(result.Stdout, 200_000);
  }

  private void LoadJS(PluginRecord r) {
    string dir = Path.Combine(Settings.PluginsDir, r.Id);
    JsonObject m = Manifest(r.Id);
    string? entry = m.Str("main");
    if (entry == null) {
      try {
        string pkgPath = Path.Combine(dir, "package.json");
        if (File.Exists(pkgPath)) entry = Json.Object(File.ReadAllText(pkgPath)).Str("main");
      } catch { }
    }
    string entryName = entry ?? "index.js";
    string? entryPath = Confined(dir, entryName);
    if (entryPath == null) { MarkBroken(r.Id, "entry escapes plugin dir"); return; }
    string? src = DshIO.ReadAllTextStrict(entryPath);
    if (src == null) { MarkBroken(r.Id, $"entry {entryName} unreadable"); return; }
    JSRuntime rt = new JSRuntime(r.Id, dir, this);
    _jsRuntimes[r.Id] = rt;
    rt.Enqueue(() => rt.Start(src, entryPath));
    string id = r.Id;
    _ = Task.Delay(TimeSpan.FromSeconds(25)).ContinueWith(_ => {
      if (!rt.StartCompleted) MarkBroken(id, "JS plugin load timed out", rt);
    });
  }

  public void MarkBroken(string id, string why, JSRuntime? runtime = null) {
    bool didChange = WithRegistry(() => {
      if (runtime != null && _jsRuntimes.TryGetValue(id, out JSRuntime? cur) && !ReferenceEquals(cur, runtime))
        return false;
      int i = _records.FindIndex(r => r.Id == id);
      if (i < 0) return false;
      _records[i].Broken = why;
      string dirPath = Path.Combine(Settings.PluginsDir, id);
      foreach (KeyValuePair<string, string> kv in _jsTools.Where(kv => kv.Value == id).ToList()) {
        _jsTools.Remove(kv.Key);
        _toolSpecs.Remove(kv.Key);
      }
      foreach (KeyValuePair<string, (string Dir, string Bin)> kv in _nativeTools.Where(kv => kv.Value.Dir == dirPath).ToList()) {
        _nativeTools.Remove(kv.Key);
        _toolSpecs.Remove(kv.Key);
      }
      _commands.RemoveAll(c => c.Plugin == id);
      _skills.RemoveAll(s => s.Plugin == id);
      return true;
    });
    if (didChange) Changed?.Invoke();
  }

  public bool IsCurrent(JSRuntime runtime)
      => WithRegistry(() => _jsRuntimes.TryGetValue(runtime.PluginID, out JSRuntime? cur) && ReferenceEquals(cur, runtime));

  public void RuntimeDidChange(JSRuntime runtime) {
    if (IsCurrent(runtime)) Changed?.Invoke();
  }

  public static bool IsBuiltinTool(string n) =>
      new[] { "bash", "read", "write", "edit", "grep", "glob", "web_fetch", "web_search",
        "schedule_create", "schedule_list", "schedule_delete", "subagent", "plugin_manager" }.Contains(n);

  public void RegisterTool(string pluginID, string specJSON) {
    JsonObject o = Json.Object(specJSON);
    string? n = o.Str("name");
    if (n == null || IsBuiltinTool(n)) return;
    WithRegistry(() => {
      if (_jsTools.ContainsKey(n) || _nativeTools.ContainsKey(n)) return;
      _toolSpecs[n] = new ToolSpec {
        Name = n,
        Description = o.Str("description") ?? "",
        Parameters = o.Obj("parameters") ?? DefaultParameters(),
      };
      _jsTools[n] = pluginID;
    });
  }

  public void RegisterCommand(string pluginID, string name, string template)
      => WithRegistry(() => _commands.Add((pluginID, name, template)));

  public void RegisterSkill(string pluginID, string name, string markdown)
      => WithRegistry(() => _skills.Add((pluginID, name, markdown)));

  public List<ToolSpec> AgentToolSpecs() => WithRegistry(() => _toolSpecs.Values.ToList());

  public async Task<string?> InvokeTool(string name, JsonObject args) {
    (JSRuntime? js, (string Dir, string Bin)? native) = WithRegistry(() => {
      JSRuntime? rt = null;
      if (_jsTools.TryGetValue(name, out string? p)) _jsRuntimes.TryGetValue(p, out rt);
      (string Dir, string Bin)? n = _nativeTools.TryGetValue(name, out (string Dir, string Bin) v) ? v : null;
      return (rt, n);
    });
    if (js != null) return await js.InvokeTool(name, Json.Compact(args));
    if (native != null) return await RunNative(name, native.Value.Dir, native.Value.Bin, args);
    return null;
  }

  public List<(string Plugin, string Name, string Template)> SlashCommands()
      => WithRegistry(() => _commands.ToList());

  public string? ExpandCommand(string name, string args) {
    string? template = null;
    WithRegistry(() => {
      foreach ((string Plugin, string Name, string Template) c in _commands)
        if (c.Name == name) { template = c.Template; break; }
    });
    return template?.Replace("{args}", args).Replace("$ARGUMENTS", args);
  }

  public string SkillBlocks() => WithRegistry(() =>
      string.Join("\n\n", _skills.Select(s => $"### Skill: {s.Name} (plugin {s.Plugin})\n{s.Markdown}")));

  public string Install(Uri from) => Install(from.IsFile ? from.LocalPath : from.AbsolutePath);

  public string Install(string fromDir) {
    string src = fromDir;
    bool exists = File.Exists(src) || Directory.Exists(src);
    if (!exists) throw ToolError.Failed($"{src} is not a directory or file");
    if (!Directory.Exists(src) || File.Exists(src)) {
      string id = Path.GetFileNameWithoutExtension(src);
      ValidatePluginID(id);
      string dest = Path.Combine(Settings.PluginsDir, id);
      if (File.Exists(dest) || Directory.Exists(dest))
        throw ToolError.Failed($"plugin {id} already installed; uninstall it first");
      Directory.CreateDirectory(dest);
      File.Copy(src, Path.Combine(dest, "index.js"));
      WriteManifestStub(id, "js", id);
      Reload();
      return $"installed {id} (wrapped single file)";
    }
    string trimmed = src.Length > 1 ? src.TrimEnd('/') : src;
    string id2 = Path.GetFileName(trimmed);
    ValidatePluginID(id2);
    string dest2 = Path.Combine(Settings.PluginsDir, id2);
    string srcStd = Path.GetFullPath(trimmed);
    string destStd = Path.GetFullPath(dest2);
    if (destStd.StartsWith(srcStd + "/", StringComparison.Ordinal) || srcStd == destStd)
      throw ToolError.Failed("install source contains the plugins directory");
    if (File.Exists(dest2) || Directory.Exists(dest2))
      throw ToolError.Failed($"plugin {id2} already installed; uninstall it first");
    long total = 0;
    CheckBundle(srcStd, ref total);
    string tmp = Path.Combine(Settings.PluginsDir,
        $".install-{Guid.NewGuid().ToString("D").ToUpperInvariant()}");
    try {
      DshIO.CopyDirectory(srcStd, tmp);
      Directory.Move(tmp, dest2);
    } catch {
      try { Directory.Delete(tmp, recursive: true); } catch { }
      throw;
    }
    if (!File.Exists(Path.Combine(dest2, "plugin.json"))) {
      string kind = File.Exists(Path.Combine(dest2, "bin")) ? "native" : "js";
      WriteManifestStub(id2, kind, id2);
    } else {
      ForceDisabled(dest2);
    }
    Reload();
    return $"installed {id2}";
  }

  private static void CheckBundle(string dir, ref long total) {
    foreach (FileSystemInfo fsi in new DirectoryInfo(dir).EnumerateFileSystemInfos()) {
      if (fsi.LinkTarget != null)
        throw ToolError.Failed($"plugin bundle contains a symlink: {fsi.Name}");
      try { total += new FileInfo(fsi.FullName).Length; } catch { }
      if (total > 50_000_000) throw ToolError.Failed("plugin bundle too large (>50MB)");
      if (fsi is DirectoryInfo di) CheckBundle(di.FullName, ref total);
    }
  }

  public static void ValidatePluginID(string id) {
    if (id.Length == 0 || id == "." || id == ".." || id.Contains('/') || id.Contains('\\'))
      throw ToolError.Failed($"invalid plugin id: {id}");
  }

  private static void WriteManifestStub(string id, string kind, string name) {
    JsonObject m = new JsonObject { ["id"] = id, ["name"] = name, ["kind"] = kind, ["main"] = "index.js" };
    string u = Path.Combine(Settings.PluginsDir, id, "plugin.json");
    try { DshIO.WriteAtomic(u, Encoding.UTF8.GetBytes(Json.Compact(m))); } catch { }
  }

  private static void ForceDisabled(string dir) {
    string u = Path.Combine(dir, "plugin.json");
    try {
      if (Json.Parse(File.ReadAllText(u)) is not JsonObject m) return;
      m["enabled"] = false;
      DshIO.WriteAtomic(u, Encoding.UTF8.GetBytes(Json.Compact(m)));
    } catch { }
  }

  public void Uninstall(string id) {
    ValidatePluginID(id);
    if (!WithRegistry(() => _records.Any(r => r.Id == id)))
      throw ToolError.Failed($"no plugin {id}");
    string target = Path.GetFullPath(Path.Combine(Settings.PluginsDir, id));
    string targetParent = Path.GetFullPath(Path.GetDirectoryName(target) ?? "");
    if (targetParent != Path.GetFullPath(Settings.PluginsDir))
      throw ToolError.Failed($"invalid plugin id: {id}");
    WithRegistry(() => {
      if (_jsRuntimes.Remove(id, out JSRuntime? rt)) rt.Dispose();
    });
    Directory.Delete(target, recursive: true);
    Reload();
  }

  public void SetEnabled(string id, bool enabled) {
    bool found = WithRegistry(() => {
      int i = _records.FindIndex(r => r.Id == id);
      if (i < 0) return false;
      _records[i].Enabled = enabled;
      return true;
    });
    if (!found) throw ToolError.Failed($"no plugin {id}");
    SetManifestEnabled(id, enabled);
    Reload();
  }

  private void SetManifestEnabled(string id, bool enabled) {
    JsonObject m = Manifest(id);
    m["enabled"] = enabled;
    string u = Path.Combine(Settings.PluginsDir, id, "plugin.json");
    try { DshIO.WriteAtomic(u, Encoding.UTF8.GetBytes(Json.Compact(m))); } catch { }
  }

  public string DescribeForAgent() {
    List<PluginRecord> recs = Records;
    if (recs.Count == 0) return "no plugins installed";
    return string.Join("\n", recs.Select(r =>
        $"{(r.Enabled ? "on " : "off")} [{KindRawValue(r.Kind)}] {r.Id} {r.Version}"
        + (r.Broken != null ? $" | BROKEN: {r.Broken}" : "")
        + $" | {r.Desc}"));
  }

  private static string KindRawValue(PluginKind k) => k switch {
    PluginKind.Js => "js",
    PluginKind.Native => "native",
    PluginKind.Manifest => "manifest",
    _ => "js",
  };
}
