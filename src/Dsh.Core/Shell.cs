using System.Diagnostics;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;

namespace Dsh;

public static class Shell {
  public static void Drain(Stream handle, OutputBuffer box, CountdownEvent? group = null) {
    group?.AddCount();
    Task.Run(() => {
      try {
        byte[] chunk = new byte[65_536];
        int n;
        while ((n = handle.Read(chunk, 0, chunk.Length)) > 0)
          box.Append(chunk.AsSpan(0, n));
      } catch { } finally { group?.Signal(); }
    });
  }

  public sealed class OutputBuffer {
    private readonly object _lock = new();
    private List<byte[]> _chunks = new();
    private int _total = 0;
    private int _received = 0;
    private bool _overflowed = false;
    private readonly int _cap;
    private readonly int? _byteLimit;
    private readonly Action _onLimit;

    public OutputBuffer(int cap, int? byteLimit = null, Action? onLimit = null) {
      _cap = cap;
      _byteLimit = byteLimit;
      _onLimit = onLimit ?? (() => { });
    }

    public void Append(ReadOnlySpan<byte> d) => Append(d.ToArray());

    public void Append(byte[] d) {
      bool shouldStop;
      lock (_lock) {
        _received += d.Length;
        shouldStop = !_overflowed && _byteLimit is int limit && _received > limit;
        if (shouldStop) _overflowed = true;
        _chunks.Add(d);
        _total += d.Length;
        int excess = _total - _cap;
        while (excess > 0 && _chunks.Count > 0) {
          byte[] first = _chunks[0];
          if (first.Length <= excess) { _total -= first.Length; _chunks.RemoveAt(0); excess -= first.Length; } else { _chunks[0] = first.AsSpan(excess).ToArray(); _total -= excess; excess = 0; }
        }
      }
      if (shouldStop) _onLimit();
    }

    public byte[] Data() {
      lock (_lock) {
        byte[] outp = new byte[_total];
        int off = 0;
        foreach (byte[] c in _chunks) { Buffer.BlockCopy(c, 0, outp, off, c.Length); off += c.Length; }
        return outp;
      }
    }

    public bool ExceededLimit { get { lock (_lock) return _overflowed; } }
  }

  public sealed class ProcessControl {
    private readonly object _lock = new();
    private Process? _process;
    private bool _cancelled = false;

    public void Install(Process process) {
      bool shouldCancel;
      lock (_lock) {
        _process = process;
        shouldCancel = _cancelled;
      }
      if (shouldCancel) Shell.KillTree(process);
    }

    public void Cancel() {
      Process? process;
      lock (_lock) {
        _cancelled = true;
        process = _process;
      }
      if (process != null && IsRunning(process)) Shell.KillTree(process);
    }

    public void Finish() {
      lock (_lock) _process = null;
    }
  }

  private static bool IsRunning(Process p) {
    try { return !p.HasExited; } catch { return false; }
  }

  private const int SigTerm = 15;
  private const int SigKill = 9;

  [DllImport("libc", SetLastError = true)]
  private static extern int kill(int pid, int sig);

  [DllImport("libproc")]
  private static extern int proc_listchildpids(int ppid, int[] buffer, int buffersize);

  private const int ProcPidtbSdInfo = 3;

  [DllImport("libproc")]
  private static extern int proc_pidinfo(int pid, int flavor, ulong arg, byte[] buffer, int buffersize);

  public static void KillTree(Process proc, double grace = 2) {
    List<int> pids = ProcessTree(proc.Id);
    List<(int Pid, ulong[]? Started)> children = pids.Skip(1).Select(pid => (Pid: pid, Started: StartTime(pid))).ToList();
    foreach ((int pid, ulong[] _) in children.AsEnumerable().Reverse()) Signal(pid, SigTerm);
    Signal(proc.Id, SigTerm);
    _ = Task.Run(async () => {
      await Task.Delay(TimeSpan.FromSeconds(grace));
      foreach ((int pid, ulong[]? started) in children) {
        if (started is null) continue;
        ulong[]? now = StartTime(pid);
        if (now is not null && now.SequenceEqual(started)) Signal(pid, SigKill);
      }
      try { if (!proc.HasExited) proc.Kill(entireProcessTree: true); } catch { }
    });
  }

  private static void Signal(int pid, int sig) {
    try { kill(pid, sig); } catch { }
  }

  public static ulong[]? StartTime(int pid) {
    byte[] buf = new byte[1024];
    int r = proc_pidinfo(pid, ProcPidtbSdInfo, 0, buf, buf.Length);
    if (r < 64) return null;
    return new[] { BitConverter.ToUInt64(buf, 48), BitConverter.ToUInt64(buf, 56) };
  }

  private static List<int> ProcessTree(int root) {
    List<int> pids = new List<int> { root };
    HashSet<int> seen = new HashSet<int> { root };
    int cursor = 0;
    while (cursor < pids.Count && pids.Count < 32_768) {
      int parent = pids[cursor];
      cursor++;
      int[] children = new int[4096];
      int bytes = proc_listchildpids(parent, children, children.Length * sizeof(int));
      if (bytes <= 0) continue;
      int count = Math.Min(bytes / sizeof(int), children.Length);
      foreach (int child in children.Take(count))
        if (child > 0 && seen.Add(child))
          pids.Add(child);
    }
    return pids;
  }

  public struct ProcessResult {
    public string Stdout { get; set; }
    public string Stderr { get; set; }
    public int Status { get; set; }
    public bool TimedOut { get; set; }
    public bool Drained { get; set; }
    public bool OutputLimited { get; set; }
  }

  private static readonly string[] SecretMarkers = {
    "SECRET", "PASSWORD", "PASSWD", "PASSPHRASE", "TOKEN",
    "API_KEY", "APIKEY", "PRIVATE_KEY", "CREDENTIAL",
    "ACCESS_KEY", "SESSION_TOKEN", "AUTH_TOKEN",
  };

  private static readonly HashSet<string> BlockedExact = new() {
    "SSH_AUTH_SOCK", "SSH_AGENT_PID", "SSH_ASKPASS", "GIT_ASKPASS",
    "GIT_SSH_COMMAND", "GIT_SSH", "BASH_ENV", "ENV", "ZDOTDIR",
    "SHELLOPTS", "BASHOPTS", "PROMPT_COMMAND",
    "NODE_OPTIONS", "PYTHONSTARTUP", "PYTHONINSPECT",
    "RUBYOPT", "PERL5OPT", "PERLLIB", "PERL5LIB",
    "JAVA_TOOL_OPTIONS", "_JAVA_OPTIONS", "JDK_JAVA_OPTIONS",
  };

  private static readonly string[] BlockedPrefixes = { "DYLD_" };

  public static Dictionary<string, string> SanitizedEnvironment(IDictionary<string, string>? env = null) {
    if (env is null) {
      Dictionary<string, string> d = new Dictionary<string, string>();
      foreach (System.Collections.DictionaryEntry e in Environment.GetEnvironmentVariables())
        d[(string)e.Key] = (string?)e.Value ?? "";
      env = d;
    }
    Dictionary<string, string> outp = new Dictionary<string, string>(env.Count + 1);
    foreach ((string? key, string? value) in env) {
      string upper = key.ToUpperInvariant();
      if (SecretMarkers.Any(upper.Contains)) continue;
      if (BlockedExact.Contains(upper)) continue;
      if (BlockedPrefixes.Any(p => upper.StartsWith(p, StringComparison.Ordinal))) continue;
      outp[key] = value;
    }
    outp["TERM"] = "dumb";
    return outp;
  }

  public static ProcessResult Capture(string executable, IReadOnlyList<string> arguments, double timeout,
      string? cwd = null, byte[]? input = null, int? maxOutputBytes = null, ProcessControl? control = null) {
    ProcessStartInfo psi = new ProcessStartInfo { FileName = executable, UseShellExecute = false };
    foreach (string a in arguments) psi.ArgumentList.Add(a);
    if (cwd != null) psi.WorkingDirectory = cwd;
    psi.Environment.Clear();
    foreach (KeyValuePair<string, string> kv in SanitizedEnvironment()) psi.Environment[kv.Key] = kv.Value;
    psi.RedirectStandardInput = true;
    psi.RedirectStandardOutput = true;
    psi.RedirectStandardError = true;
    Process proc = new Process { StartInfo = psi };
    proc.Start();
    if (input is null)
      proc.StandardInput.Close();
    control?.Install(proc);
    OutputBuffer oBox = new OutputBuffer(cap: 4_000_000, byteLimit: maxOutputBytes,
                                onLimit: () => control?.Cancel());
    OutputBuffer eBox = new OutputBuffer(cap: 1_000_000);
    CountdownEvent group = new CountdownEvent(1);
    Drain(proc.StandardOutput.BaseStream, oBox, group);
    Drain(proc.StandardError.BaseStream, eBox, group);
    group.Signal();
    if (input != null) {
      Task.Run(() => {
        try {
          proc.StandardInput.BaseStream.Write(input, 0, input.Length);
          proc.StandardInput.Close();
        } catch { }
      });
    }
    DateTime deadline = DateTime.UtcNow.AddSeconds(Math.Max(0, timeout));
    while (IsRunning(proc) && DateTime.UtcNow < deadline) Thread.Sleep(TimeSpan.FromSeconds(0.02));
    bool timedOut = IsRunning(proc);
    if (timedOut) KillTree(proc);
    proc.WaitForExit();
    control?.Finish();
    bool drained = group.Wait(TimeSpan.FromSeconds(3));
    return new ProcessResult {
      Stdout = Encoding.UTF8.GetString(oBox.Data()),
      Stderr = Encoding.UTF8.GetString(eBox.Data()),
      Status = proc.ExitCode,
      TimedOut = timedOut,
      Drained = drained,
      OutputLimited = oBox.ExceededLimit,
    };
  }

  private static string Combined(ProcessResult result, double timeout, bool includeStatus) {
    string output = result.Stdout;
    if (result.Stderr.Length != 0) output += (output.Length == 0 ? "" : "\n") + result.Stderr;
    if (result.TimedOut) output += $"\n(killed: exceeded {(int)timeout}s)";
    if (!result.Drained) output += "\n(output may be incomplete: pipe holders still running)";
    if (includeStatus && result.Status != 0) output += $"\n(exit {result.Status})";
    if (Graphemes.Count(output) > 100_000)
      output = Graphemes.Suffix(output, 100_000) + "\n(output truncated to last 100KB)";
    return output.Length == 0 ? "(no output)" : output;
  }

  public static TaskScheduler BlockingQueue => TaskScheduler.Default;

  public static async Task<ProcessResult> CaptureAsync(string executable, IReadOnlyList<string> arguments, double timeout,
      string? cwd = null, byte[]? input = null, int? maxOutputBytes = null, CancellationToken cancellationToken = default) {
    ProcessControl control = new ProcessControl();
    using CancellationTokenRegistration reg = cancellationToken.Register(() => control.Cancel());
    return await Task.Run(() => Capture(executable, arguments, timeout, cwd, input, maxOutputBytes, control));
  }

  public static async Task<string> Run(string command, string cwd, double timeout, SandboxPolicy? sandbox) {
    (string? exe, List<string>? args) = Launch(command, sandbox);
    ProcessResult result = await CaptureAsync(exe, args, timeout, cwd: cwd);
    return Annotate(Combined(result, timeout, includeStatus: true), result, sandbox);
  }

  public static string RunSync(string command, string cwd, double timeout, SandboxPolicy? sandbox) {
    (string? exe, List<string>? args) = Launch(command, sandbox);
    ProcessResult result = Capture(exe, args, timeout, cwd: cwd);
    return Annotate(Combined(result, timeout, includeStatus: false), result, sandbox);
  }

  private static (string Exe, List<string> Args) Launch(string command, SandboxPolicy? sandbox) {
    const string zsh = "/bin/zsh";
    if (sandbox is null || !sandbox.Value.IsConfined) return (zsh, new List<string> { "-c", command });
    if (!SandboxPolicy.IsAvailable) throw ToolError.Failed(SandboxPolicy.UnavailableMessage);
    return sandbox.Value.Wrap(zsh, new List<string> { "-c", command });
  }

  private static string Annotate(string text, ProcessResult result, SandboxPolicy? sandbox) {
    if (sandbox is { } s && result.Status != 0) {
      string? hint = SandboxPolicy.DenialHint(result.Stdout + result.Stderr, s);
      if (hint != null) return text + "\n" + hint;
    }
    return text;
  }
}

internal static class Graphemes {
  public static int Count(string s) {
    if (s.Length == 0) return 0;
    int c = 0;
    TextElementEnumerator e = StringInfo.GetTextElementEnumerator(s);
    while (e.MoveNext()) c++;
    return c;
  }

  public static string Prefix(string s, int max) {
    if (max <= 0) return "";
    if (s.Length <= max) return s;
    int seen = 0;
    int end = 0;
    TextElementEnumerator e = StringInfo.GetTextElementEnumerator(s);
    while (e.MoveNext()) {
      seen++;
      if (seen > max) break;
      end = e.ElementIndex + e.GetTextElement().Length;
    }
    return s.Substring(0, end);
  }

  public static string Suffix(string s, int max) {
    if (max <= 0) return "";
    if (s.Length <= max) return s;
    int total = Count(s);
    if (total <= max) return s;
    int skip = total - max;
    int seen = 0;
    int start = 0;
    TextElementEnumerator e = StringInfo.GetTextElementEnumerator(s);
    while (e.MoveNext()) {
      seen++;
      if (seen > skip) { start = e.ElementIndex; break; }
    }
    return s.Substring(start);
  }
}

public static class Wildcard {
  private static readonly System.Text.RegularExpressions.Regex NeverMatches =
      new System.Text.RegularExpressions.Regex("a^", System.Text.RegularExpressions.RegexOptions.Compiled);

  public static System.Text.RegularExpressions.Regex Regex(string pattern) {
    StringBuilder rx = new StringBuilder();
    int[] runes = pattern.EnumerateRunes().Select(r => r.Value).ToArray();
    int i = 0;
    while (i < runes.Length) {
      int c = runes[i];
      if (c == '*') {
        if (i + 1 < runes.Length && runes[i + 1] == '*') {
          if (i + 2 < runes.Length && runes[i + 2] == '/') { rx.Append("(?:.*/)?"); i += 3; } else { rx.Append(".*"); i += 2; }
        } else { rx.Append("[^/]*"); i++; }
      } else if (c == '?') { rx.Append("[^/]"); i++; } else { rx.Append(System.Text.RegularExpressions.Regex.Escape(char.ConvertFromUtf32(c))); i++; }
    }
    try { return new System.Text.RegularExpressions.Regex("^" + rx + "$", System.Text.RegularExpressions.RegexOptions.Compiled); } catch (ArgumentException) { return NeverMatches; }
  }
}
