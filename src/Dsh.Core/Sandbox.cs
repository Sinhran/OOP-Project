using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Serialization;

namespace Dsh;

public enum SandboxMode { ReadOnly, WorkspaceWrite, FullAccess }

public static class SandboxModeExtensions {
  public static string Label(this SandboxMode mode) => mode switch {
    SandboxMode.ReadOnly => "Read-only",
    SandboxMode.WorkspaceWrite => "Workspace only",
    SandboxMode.FullAccess => "Full access (no sandbox)",
    _ => "",
  };

  public static string Details(this SandboxMode mode) => mode switch {
    SandboxMode.ReadOnly => "Commands can read files but not change any.",
    SandboxMode.WorkspaceWrite => "Commands can change files only in the workspace and temporary folders.",
    SandboxMode.FullAccess => "Commands can change anything your account can. Not recommended.",
    _ => "",
  };
}

public struct SandboxPolicy : IEquatable<SandboxPolicy> {
  public SandboxMode Mode { get; set; }
  public List<string> WritableRoots { get; set; }
  public bool Network { get; set; }
  public bool ProtectSecrets { get; set; }

  public SandboxPolicy() {
    Mode = default;
    WritableRoots = new List<string>();
    Network = true;
    ProtectSecrets = true;
  }

  public bool IsConfined => Mode != SandboxMode.FullAccess;

  public static SandboxPolicy Current(string workspace, SandboxMode? mode = null, IReadOnlyList<string>? extraRoots = null) {
    Settings s = Settings.Shared;
    List<string> roots = new List<string> { workspace };
    if (extraRoots != null) roots.AddRange(extraRoots);
    return new SandboxPolicy {
      Mode = mode ?? s.SandboxMode,
      WritableRoots = roots,
      Network = s.SandboxNetwork,
      ProtectSecrets = s.SandboxProtectSecrets,
    };
  }

  public static readonly (string Path, bool IsFile)[] ProtectedPaths = {
    (".ssh", false), (".gnupg", false), (".aws", false), (".azure", false),
    (".config/gcloud", false), (".config/gh", false),
    (".netrc", true), (".git-credentials", true), (".pypirc", true),
    ("Library/Keychains", false), ("Library/Cookies", false),
    ("Library/Mail", false), ("Library/Messages", false), ("Library/Safari", false),
    ("Library/Application Support/Google/Chrome", false),
    ("Library/Application Support/Firefox", false),
    ("Library/Application Support/BraveSoftware", false),
    ("Library/Application Support/Arc", false),
    ("Library/Application Support/dsh-proper", false),
  };

  public string Profile(string? home = null) {
    home ??= Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    List<string> forms = new List<string> { "(version 1)", "(allow default)", "(deny file-write*)" };
    List<string> writable = new List<string> { $"(literal {Sbpl("/dev/null")})" };
    if (Mode == SandboxMode.WorkspaceWrite) {
      IEnumerable<string> roots = (WritableRoots ?? new List<string>()).Concat(TempRoots);
      foreach (string? root in roots.Select(Canonical).Distinct().OrderBy(r => r, StringComparer.Ordinal))
        writable.Add($"(subpath {Sbpl(root)})");
    }
    forms.Add($"(allow file-write* {string.Join(" ", writable)})");
    if (ProtectSecrets) {
      IEnumerable<string> filters = ProtectedPaths.Select(entry => {
        string full = Canonical(AppendingPathComponent(home, entry.Path));
        return entry.IsFile ? $"(literal {Sbpl(full)})" : $"(subpath {Sbpl(full)})";
      });
      forms.Add($"(deny file-read* file-write* {string.Join(" ", filters)})");
    }
    if (!Network) {
      forms.Add("(deny network-outbound (remote ip))");
      forms.Add("(deny network-inbound (local ip))");
    }
    return string.Join(" ", forms);
  }

  public (string Exe, List<string> Args) Wrap(string executable, IReadOnlyList<string> arguments) {
    if (!IsConfined) return (executable, arguments.ToList());
    List<string> args = new List<string> { "-p", Profile(), executable };
    args.AddRange(arguments);
    return (SandboxExec, args);
  }

  public static readonly string SandboxExec = "/usr/bin/sandbox-exec";

  public static List<string> TempRoots {
    get {
      List<string> roots = new List<string> { "/private/tmp", Path.GetTempPath() };
      string? cache = DarwinUserCacheDir();
      if (cache != null) roots.Add(cache);
      return roots;
    }
  }

  private const int CsDarwinUserCacheDir = 65538;

  [DllImport("libc")]
  private static extern nint confstr(int name, byte[] buf, nint len);

  private static string? DarwinUserCacheDir() {
    byte[] buffer = new byte[1024];
    if (confstr(CsDarwinUserCacheDir, buffer, buffer.Length) <= 0) return null;
    int z = Array.IndexOf(buffer, (byte)0);
    return Encoding.UTF8.GetString(buffer, 0, z < 0 ? buffer.Length : z);
  }

  public static string Canonical(string path) {
    string p = StandardizingPath(path);
    string? real = RealPath(p);
    if (real != null) p = real;
    else if (p.StartsWith("/tmp/", StringComparison.Ordinal) || p == "/tmp") p = "/private" + p;
    else if (p.StartsWith("/var/", StringComparison.Ordinal)) p = "/private" + p;
    return p.Length > 1 && p.EndsWith('/') ? p.Substring(0, p.Length - 1) : p;
  }

  private static string StandardizingPath(string path) {
    string p = path.ExpandingTilde();
    try { p = Path.GetFullPath(p); } catch { }
    while (p.Length > 1 && p.EndsWith('/')) p = p.Substring(0, p.Length - 1);
    return p;
  }

  [DllImport("libc")]
  private static extern IntPtr realpath(string path, IntPtr resolved);

  [DllImport("libc")]
  private static extern void free(IntPtr ptr);

  private static string? RealPath(string path) {
    try {
      nint ptr = realpath(path, IntPtr.Zero);
      if (ptr == IntPtr.Zero) return null;
      try { return Marshal.PtrToStringUTF8(ptr); } finally { free(ptr); }
    } catch { return null; }
  }

  private static string AppendingPathComponent(string path, string component)
      => path.EndsWith('/') ? path + component : path + "/" + component;

  public static string Sbpl(string s) =>
      "\"" + s.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

  public static readonly bool IsAvailable = ProbeIsAvailable();

  private const int XOk = 1;

  [DllImport("libc")]
  private static extern int access(string path, int mode);

  private static bool ProbeIsAvailable() {
    try { if (access(SandboxExec, XOk) != 0) return false; } catch { return false; }
    SandboxPolicy probe = new SandboxPolicy { Mode = SandboxMode.ReadOnly, WritableRoots = new List<string>() };
    (string? exe, List<string>? args) = probe.Wrap("/usr/bin/true", new List<string>());
    try {
      ProcessStartInfo psi = new ProcessStartInfo {
        FileName = exe,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true,
      };
      foreach (string a in args) psi.ArgumentList.Add(a);
      using Process? p = Process.Start(psi);
      if (p == null) return false;
      p.WaitForExit();
      return p.ExitCode == 0;
    } catch { return false; }
  }

  public const string UnavailableMessage = "The sandbox isn't working on this Mac (sandbox-exec failed), so the command was blocked instead of running unconfined. To run commands without it, set Settings → Sandbox to Full access.";

  public static string? DenialHint(string output, SandboxPolicy policy) {
    if (!policy.IsConfined) return null;
    bool hit = output.Contains("operation not permitted", StringComparison.OrdinalIgnoreCase)
        || (output.Contains("Couldn't connect to server") && !policy.Network);
    if (!hit) return null;
    string reach = policy.Mode == SandboxMode.ReadOnly
        ? "it can't change any files"
        : "it can change files only in the workspace and temporary folders";
    if (policy.ProtectSecrets) reach += ", can't read credentials (~/.ssh, ~/.aws, Keychains, browser data)";
    if (!policy.Network) reach += ", and has no network access";
    return $"[sandbox] This command runs sandboxed: {reach}. If the task really needs more, retry with \"unsandboxed\": true. That asks the user to approve this one command outside the sandbox.";
  }

  public bool Equals(SandboxPolicy other)
      => Mode == other.Mode && Network == other.Network && ProtectSecrets == other.ProtectSecrets
         && (WritableRoots ?? new List<string>()).SequenceEqual(other.WritableRoots ?? new List<string>());

  public override bool Equals(object? obj) => obj is SandboxPolicy other && Equals(other);

  public override int GetHashCode()
      => HashCode.Combine(Mode, Network, ProtectSecrets,
          string.Join("\n", WritableRoots ?? new List<string>()));

  public static bool operator ==(SandboxPolicy left, SandboxPolicy right) => left.Equals(right);
  public static bool operator !=(SandboxPolicy left, SandboxPolicy right) => !left.Equals(right);
}
