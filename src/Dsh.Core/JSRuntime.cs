using System.Text;
using System.Text.Json.Nodes;
using System.Threading.Channels;
using Jint;
using Jint.Native;
using Jint.Native.Array;
using Jint.Runtime;

namespace Dsh;

public sealed class JSRuntime {
  public string PluginID { get; }
  public string Dir { get; }
  internal readonly SerialExecutor Queue;
  private Jint.Engine? _jsEngine;
  private readonly object _gate = new();
  private bool _disposed;
  private bool _startDone;
  private readonly WeakReference<PluginEngine> _engineRef;
  private string? _pendingException;
  private bool _loading = true;
  private readonly CancellationTokenSource _cts = new();

  public JSRuntime(string pluginID, string dir, PluginEngine engine) {
    PluginID = pluginID;
    Dir = dir;
    Queue = new SerialExecutor("dsh.plugin.js");
    _engineRef = new WeakReference<PluginEngine>(engine);
  }

  private PluginEngine? Engine => _engineRef.TryGetTarget(out PluginEngine? e) ? e : null;

  public bool Disposed { get { lock (_gate) return _disposed; } }
  public bool StartCompleted { get { lock (_gate) return _startDone; } }

  public void Enqueue(Action action) => Queue.Enqueue(action);

  public void Dispose() {
    Kill();
  }

  public void Kill() {
    lock (_gate) _disposed = true;
    try { _cts.Cancel(); } catch { }
    Queue.Enqueue(() => {
      Engine? e = _jsEngine;
      _jsEngine = null;
      if (e != null) { try { e.Dispose(); } catch { } }
    });
  }

  private bool AcceptsCallbacks => !Disposed && (Engine?.IsCurrent(this) ?? false);

  private string StateFile => Path.Combine(Dir, "state.json");

  private Dictionary<string, string> StoreLoad() {
    try {
      if (!File.Exists(StateFile)) return new Dictionary<string, string>();
      if (Json.Parse(File.ReadAllText(StateFile)) is not JsonObject o) return new Dictionary<string, string>();
      Dictionary<string, string> d = new Dictionary<string, string>();
      foreach (KeyValuePair<string, JsonNode?> kv in o) {
        if (kv.Value is JsonValue jv && jv.TryGetValue<string>(out string? s)) d[kv.Key] = s;
        else return new Dictionary<string, string>();
      }
      return d;
    } catch { return new Dictionary<string, string>(); }
  }

  private void StoreSave(Dictionary<string, string> o)
      => DshIO.WriteAtomic(StateFile, Encoding.UTF8.GetBytes(Json.Compact(o)));

  public void Start(string source, string entryPath) {
    if (Disposed) return;
    try { StartCore(source, entryPath); } finally {
      lock (_gate) _startDone = true;
      Engine?.RuntimeDidChange(this);
    }
  }

  private void StartCore(string source, string entryPath) {
    Engine jsEngine = new Jint.Engine(o => {
      o.TimeoutInterval(TimeSpan.FromSeconds(20));
      o.CancellationToken(_cts.Token);
    });
    _jsEngine = jsEngine;
    string pid = PluginID;
    string dir = Dir;

    string? Resolve(string path) => PluginEngine.Confined(dir, path);

    jsEngine.SetValue("__fsRead", new Func<string, string?>(path => {
      if (!AcceptsCallbacks) return null;
      string? p = Resolve(path); if (p == null) return null;
      return DshIO.ReadAllTextStrict(p);
    }));
    jsEngine.SetValue("__fsReadBin", new Func<string, string?>(path => {
      if (!AcceptsCallbacks) return null;
      string? p = Resolve(path); if (p == null) return null;
      try { return Convert.ToBase64String(File.ReadAllBytes(p)); } catch { return null; }
    }));
    jsEngine.SetValue("__fsWrite", new Func<string, string, bool>((path, content) => {
      if (!AcceptsCallbacks) return false;
      string? p = Resolve(path); if (p == null) return false;
      try {
        string? parent = Path.GetDirectoryName(p);
        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
        DshIO.WriteAtomic(p, Encoding.UTF8.GetBytes(content));
        return true;
      } catch { return false; }
    }));
    jsEngine.SetValue("__fsExists", new Func<string, bool>(path => {
      if (!AcceptsCallbacks) return false;
      string? p = Resolve(path); if (p == null) return false;
      return File.Exists(p) || Directory.Exists(p);
    }));
    jsEngine.SetValue("__fsList", new Func<string, JsValue>(path => {
      JsArray empty = new JsArray(jsEngine, Array.Empty<JsValue>());
      if (!AcceptsCallbacks) return empty;
      string? p = Resolve(path); if (p == null) return empty;
      try {
        return new JsArray(jsEngine, Directory.GetFileSystemEntries(p)
            .Select(e => (JsValue)(Path.GetFileName(e) ?? "")).ToArray());
      } catch { return empty; }
    }));
    jsEngine.SetValue("__fsMkdir", new Func<string, bool>(path => {
      if (!AcceptsCallbacks) return false;
      string? p = Resolve(path); if (p == null) return false;
      try { Directory.CreateDirectory(p); return true; } catch { return false; }
    }));
    jsEngine.SetValue("__fsDelete", new Func<string, bool>(path => {
      if (!AcceptsCallbacks) return false;
      string? p = Resolve(path);
      if (p == null || p == dir) return false;
      try {
        if (File.Exists(p)) { File.Delete(p); return true; }
        if (Directory.Exists(p)) { Directory.Delete(p, recursive: true); return true; }
        return false;
      } catch { return false; }
    }));
    jsEngine.SetValue("__fsIsDirectory", new Func<string, bool>(path => {
      if (!AcceptsCallbacks) return false;
      string? p = Resolve(path); if (p == null) return false;
      return Directory.Exists(p);
    }));
    JsValue MkExec(string output, bool denied) =>
        new JsArray(jsEngine, new JsValue[] { output, denied ? JsBoolean.True : JsBoolean.False });
    jsEngine.SetValue("__exec", new Func<string, double, JsValue>((cmd, timeoutMs) => {
      if (!AcceptsCallbacks) return MkExec("", false);
      if (Tools.Category(ToolCategory.Shell, Settings.Shared.Autonomy)) {
        DshIO.NSLog($"[plugin:{pid}] shell denied: Tool permissions require approval for shell");
        return MkExec("", true);
      }
      SandboxPolicy policy = SandboxPolicy.Current(Settings.Shared.Workspace, extraRoots: new[] { dir });
      string output;
      try { output = Shell.RunSync(cmd, cwd: dir, timeout: timeoutMs / 1000, sandbox: policy); } catch { output = ""; }
      return MkExec(output, false);
    }));
    jsEngine.SetValue("__log", new Action<string>(msg => {
      if (!AcceptsCallbacks) return;
      DshIO.NSLog($"[plugin:{pid}] {msg}");
    }));
    jsEngine.SetValue("__registerTool", new Action<string>(spec => {
      if (AcceptsCallbacks && Engine is { } e) e.RegisterTool(pid, spec);
    }));
    jsEngine.SetValue("__registerCommand", new Action<string, string>((n, t) => {
      if (AcceptsCallbacks && Engine is { } e) e.RegisterCommand(pid, n, t);
    }));
    jsEngine.SetValue("__registerSkill", new Action<string, string>((n, md) => {
      if (AcceptsCallbacks && Engine is { } e) e.RegisterSkill(pid, n, md);
    }));
    jsEngine.SetValue("__storeGet", new Func<string, string?>(k => {
      if (Engine == null || !AcceptsCallbacks) return null;
      Dictionary<string, string> s = StoreLoad();
      return s.TryGetValue(k, out string? v) ? v : null;
    }));
    jsEngine.SetValue("__storeSet", new Action<string, string>((k, v) => {
      if (Engine == null || !AcceptsCallbacks) return;
      Dictionary<string, string> o = StoreLoad(); o[k] = v; StoreSave(o);
    }));
    jsEngine.SetValue("__configJSON", new Func<string>(() => {
      if (!AcceptsCallbacks) return "{}";
      try {
        JsonObject? m = Json.Parse(File.ReadAllText(Path.Combine(dir, "plugin.json"))) as JsonObject;
        JsonNode? cfg = (m != null && m.TryGetPropertyValue("config", out JsonNode? c)) ? c : new JsonObject();
        return Json.Compact(cfg);
      } catch { return "{}"; }
    }));
    jsEngine.SetValue("__setTimer", new Func<double, double, int>((cbID, ms) => {
      if (Engine == null || !AcceptsCallbacks || !double.IsFinite(ms)) return 0;
      double delay = Math.Min(Math.Max(ms / 1000, 0), 86_400);
      Queue.EnqueueAfter(TimeSpan.FromSeconds(delay), () => {
        if (Engine != null && AcceptsCallbacks && _jsEngine != null)
          Eval(_jsEngine, $"__dshFireTimer({(int)cbID})");
      });
      return 1;
    }));
    jsEngine.SetValue("__pluginDir", dir);
    jsEngine.SetValue("__entryPath", entryPath);

    Eval(jsEngine, Prelude);
    Eval(jsEngine, source);
    if (!Disposed) Eval(jsEngine, "__dshApply()");
    _loading = false;
  }

  private void Eval(Jint.Engine jsEngine, string script) {
    try { jsEngine.Evaluate(script); } catch (Exception ex) {
      string message = ExceptionText(ex);
      if (_loading) {
        if (AcceptsCallbacks) Engine?.MarkBroken(PluginID, $"JS: {message}", this);
      } else _pendingException = message;
    }
  }

  private static string ExceptionText(Exception ex) {
    if (ex is JavaScriptException jse) {
      try {
        JsValue? err = jse.Error;
        if (err is not null && !err.IsUndefined() && !err.IsNull()) return err.ToString();
      } catch { }
      return jse.Message;
    }
    if (ex is TimeoutException) return "JavaScript execution terminated";
    return ex.Message;
  }

  public static string JsLiteral(string s) {
    string encoded;
    try { encoded = Json.Compact(new JsonArray(s)); } catch { return "\"\""; }
    if (encoded.Length < 2) return "\"\"";
    return encoded.Substring(1, encoded.Length - 2)
        .Replace("\u2028", "\\u2028")
        .Replace("\u2029", "\\u2029");
  }

  public async Task<string> InvokeTool(string name, string args) {
    Once once = new Once();
    TaskCompletionSource<string> tcs = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
    Queue.Enqueue(() => {
      Engine? jsEngine = _jsEngine;
      if (jsEngine == null || Disposed) {
        if (once.Claim()) tcs.TrySetException(ToolError.Failed($"plugin {PluginID} not running"));
        return;
      }
      _pendingException = null;
      try {
        JsValue? v = jsEngine.Evaluate($"__dshInvoke({JsLiteral(name)}, {JsLiteral(args)})");
        string? thrown = _pendingException;
        _pendingException = null;
        if (thrown != null) {
          if (once.Claim()) tcs.TrySetException(ToolError.Failed(thrown));
        } else if (once.Claim()) {
          tcs.TrySetResult(v is null || v.IsUndefined() ? "" : v.ToString());
        }
      } catch (Exception ex) {
        string thrown = _pendingException ?? ExceptionText(ex);
        _pendingException = null;
        if (once.Claim()) tcs.TrySetException(ToolError.Failed(thrown));
      }
    });
    _ = Task.Delay(TimeSpan.FromSeconds(60)).ContinueWith(_ => {
      if (once.Claim()) {
        Engine?.MarkBroken(PluginID, $"tool {name} timed out", this);
        Kill();
        tcs.TrySetException(ToolError.Failed($"plugin {PluginID} tool {name} timed out"));
      }
    });
    return await tcs.Task;
  }

  private const string Prelude = """
    var __dshTools = {}, __dshTimers = {};
    var module = { exports: {} };
    var exports = module.exports;
    var console = {
      log: function(){ __log(Array.prototype.map.call(arguments, String).join(' ')); },
      warn: function(){ __log('warn: ' + Array.prototype.map.call(arguments, String).join(' ')); },
      error: function(){ __log('error: ' + Array.prototype.map.call(arguments, String).join(' ')); }
    };
    var process = { env: {}, cwd: function(){ return __pluginDir; }, argv: ['dsh-plugin'] };

    function __pathJoin(){
      var parts = Array.prototype.slice.call(arguments).filter(function(p){ return p && p.length; });
      var out = parts.join('/').replace(/\/+/g, '/');
      var abs = out.charAt(0) === '/';
      var segs = out.split('/'); var stack = [];
      for (var i=0;i<segs.length;i++){ var s=segs[i];
        if (!s || s==='.') continue;
        if (s==='..') { if (stack.length && stack[stack.length-1]!=='..') stack.pop(); else if(!abs) stack.push('..'); }
        else stack.push(s);
      }
      return (abs?'/':'') + stack.join('/') || (abs?'/':'.');
    }
    var path = {
      join: __pathJoin,
      resolve: function(){ var a = Array.prototype.slice.call(arguments); a.unshift(process.cwd()); return __pathJoin.apply(null, a); },
      dirname: function(p){ var i = p.lastIndexOf('/'); return i <= 0 ? (p.charAt(0)==='/'?'/':'.') : p.substring(0,i); },
      basename: function(p, ext){ var b = p.substring(p.lastIndexOf('/')+1); if (ext && b.slice(-ext.length)===ext) b = b.slice(0,-ext.length); return b; },
      extname: function(p){ var b = p.substring(p.lastIndexOf('/')+1); var i = b.lastIndexOf('.'); return i>0 ? b.slice(i) : ''; },
      isAbsolute: function(p){ return p.charAt(0)==='/'; },
      normalize: __pathJoin
    };

    var fs = {
      readFileSync: function(p, enc){ var b = __fsReadBin(p); if (enc==='base64') return b||'';
        var t = __fsRead(p); if (t===null) throw new Error('ENOENT: '+p); return t; },
      writeFileSync: function(p, c){ if(!__fsWrite(p, String(c))) throw new Error('write failed: '+p); },
      appendFileSync: function(p, c){ var t = __fsRead(p)||''; if(!__fsWrite(p, t+String(c))) throw new Error('append failed'); },
      existsSync: function(p){ return !!__fsExists(p); },
      readdirSync: function(p){ return __fsList(p); },
      mkdirSync: function(p, o){ if(!__fsMkdir(p)) throw new Error('mkdir failed: '+p); },
      unlinkSync: function(p){ if(!__fsDelete(p)) throw new Error('unlink failed: '+p); },
      rmSync: function(p, o){ if(!__fsDelete(p)) throw new Error('rm failed: '+p); },
      statSync: function(p){ if(!__fsExists(p)) throw new Error('ENOENT: '+p);
        var directory = !!__fsIsDirectory(p);
        return { isDirectory: function(){ return directory; }, isFile: function(){ return !directory; } }; }
    };
    var os = { homedir: function(){ return __pluginDir; }, tmpdir: function(){ return '/tmp'; },
      platform: function(){ return 'darwin'; }, arch: function(){ return 'arm64'; }, EOL: '\n' };
    // __exec returns [output, denied]; a denial must not look like empty output.
    function __execChecked(cmd, timeout){
      var r = __exec(cmd, timeout);
      if (r[1]) throw new Error('EACCES: shell access denied by tool permissions');
      return r[0];
    }
    var child_process = {
      execSync: function(cmd, o){ var t = (o && o.timeout) || 60000; return __execChecked(cmd, t); }
    };

    var __requireCache = {};
    function __loadFile(p){
      var src = __fsRead(p);
      if (src === null) return null;
      var m = { exports: {} };
      var fn = new Function('module','exports','require','__filename','__dirname',
        src + '\n//# sourceURL=' + p);
      fn(m, m.exports, function(n){ return require.call({dir:path.dirname(p)}, n); }, p, path.dirname(p));
      return m.exports;
    }
    function require(name){
      if (name==='fs') return fs; if (name==='path') return path; if (name==='os') return os;
      if (name==='child_process') return child_process; if (name==='process') return process;
      var base = (this && this.dir) || __pluginDir;
      var tries = [];
      if (name.charAt(0)==='.') {
        tries = [__pathJoin(base,name), __pathJoin(base,name+'.js'), __pathJoin(base,name,'index.js')];
      } else {
        var d = base;
        for (var i=0;i<8;i++){
          tries.push(__pathJoin(d,'node_modules',name,'index.js'));
          tries.push(__pathJoin(d,'node_modules',name+'.js'));
          var pj = __pathJoin(d,'node_modules',name,'package.json');
          var pjSrc = __fsRead(pj);
          if (pjSrc) { try { var main = JSON.parse(pjSrc).main||'index.js';
            tries.push(__pathJoin(d,'node_modules',name,main)); } catch(e){} }
          d = path.dirname(d);
        }
      }
      for (var i=0;i<tries.length;i++){
        var p = tries[i];
        if (__requireCache[p]) return __requireCache[p];
        if (!__fsExists(p)) continue;
        if (p.slice(-5)==='.json') { var j = JSON.parse(__fsRead(p)); __requireCache[p]=j; return j; }
        var out = __loadFile(p);
        if (out !== null) { __requireCache[p]=out; return out; }
      }
      throw new Error('Cannot find module: ' + name);
    }

    function __dshTimerDelay(ms, fallback, repeat){
      var value = Number(ms);
      if (!isFinite(value)) value = fallback;
      return Math.min(Math.max(value, repeat ? 1 : 0), 86400000);
    }
    function __dshSchedule(fn, ms, repeat){
      if (typeof fn !== 'function') throw new TypeError('timer callback must be a function');
      var id = __dshNextTimer();
      var timer = { fn: fn, repeat: repeat, delay: __dshTimerDelay(ms, repeat ? 1000 : 0, repeat) };
      __dshTimers[id] = timer; __setTimer(id, timer.delay); return id;
    }
    function setTimeout(fn, ms){ return __dshSchedule(fn, ms, false); }
    function setInterval(fn, ms){ return __dshSchedule(fn, ms, true); }
    function clearTimeout(id){ delete __dshTimers[id]; }
    function clearInterval(id){ clearTimeout(id); }
    var __dshTimerSeq = 1000;
    function __dshNextTimer(){ return ++__dshTimerSeq; }
    function __dshFireTimer(id){
      var timer = __dshTimers[id]; if (!timer) return;
      if (!timer.repeat) delete __dshTimers[id];
      try { timer.fn(); }
      finally { if (timer.repeat && __dshTimers[id] === timer) __setTimer(id, timer.delay); }
    }

    // ---- cordis-flavored ctx ----
    var ctx = {
      tool: function(spec, fn){ if (typeof spec==='string') spec={name:spec,description:'',parameters:{type:'object',properties:{}}};
        __dshTools[spec.name]=fn; __registerTool(JSON.stringify(spec)); },
      command: function(name, template){ __registerCommand(name, template); },
      skill: function(name, markdown){ __registerSkill(name, markdown); },
      log: function(m){ __log(String(m)); },
      shell: function(cmd, timeout){ return __execChecked(cmd, timeout||60000); },
      store: {
        get: function(k){ var v=__storeGet(k); return v===null||v===undefined?undefined:JSON.parse(v); },
        set: function(k,v){ __storeSet(k, JSON.stringify(v===undefined?null:v)); }
      },
      config: JSON.parse(__configJSON()||'{}'),
      dir: __pluginDir
    };

    function __dshApply(){
      var e = module.exports;
      if (typeof e === 'function') { e(ctx); }
      else if (e && typeof e.apply==='function') { e.apply(ctx); }
      else if (e && e.default && typeof e.default==='function') { e.default(ctx); }
      else if (typeof globalThis.apply==='function') { globalThis.apply(ctx); }
    }
    function __dshInvoke(name, argsJSON){
      var fn = __dshTools[name]; if (!fn) throw new Error('no tool '+name);
      var args = JSON.parse(argsJSON||'{}');
      var out = fn(args, ctx);
      return (out===undefined||out===null)?'':(typeof out==='string'?out:JSON.stringify(out));
    }
    """;

  private sealed class Once {
    private readonly object _lock = new();
    private bool _fired;
    public bool Claim() {
      lock (_lock) { if (_fired) return false; _fired = true; return true; }
    }
  }
}

internal sealed class SerialExecutor {
  private readonly Channel<Action> _channel = Channel.CreateUnbounded<Action>(
      new UnboundedChannelOptions { SingleReader = true, SingleWriter = false });
  private readonly Task _loop;

  public SerialExecutor(string label) {
    _ = label;
    _loop = Task.Run(async () => {
      await foreach (Action action in _channel.Reader.ReadAllAsync()) {
        try { action(); } catch { }
      }
    });
  }

  public void Enqueue(Action action) => _channel.Writer.TryWrite(action);

  public void EnqueueAfter(TimeSpan delay, Action action)
      => _ = Task.Delay(delay).ContinueWith(_ => Enqueue(action), TaskContinuationOptions.ExecuteSynchronously);
}

internal static class DshIO {
  public static void NSLog(string message) => Console.Error.WriteLine(message);

  public static void WriteAtomic(string path, byte[] data) {
    string tmp = path + ".tmp";
    File.WriteAllBytes(tmp, data);
    File.Move(tmp, path, overwrite: true);
  }

  public static string? ReadAllTextStrict(string path) {
    try {
      using StreamReader r = new StreamReader(path, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true));
      return r.ReadToEnd();
    } catch { return null; }
  }

  public static bool IsExecutableFile(string path) {
    try {
      if (!File.Exists(path)) return false;
      UnixFileMode mode = File.GetUnixFileMode(path);
      return (mode & (UnixFileMode.UserExecute | UnixFileMode.GroupExecute | UnixFileMode.OtherExecute)) != 0;
    } catch { return false; }
  }

  public static void CopyDirectory(string src, string dest) {
    Directory.CreateDirectory(dest);
    foreach (string entry in Directory.EnumerateFileSystemEntries(src)) {
      string name = Path.GetFileName(entry);
      string target = Path.Combine(dest, name);
      if (Directory.Exists(entry) && !File.Exists(entry)) CopyDirectory(entry, target);
      else File.Copy(entry, target);
    }
  }

  public static List<string> SplitNewlineLines(string s)
      => s.Split(new[] { '\n', '\r', '\u2028', '\u2029', '\u0085' }, StringSplitOptions.RemoveEmptyEntries).ToList();
}
