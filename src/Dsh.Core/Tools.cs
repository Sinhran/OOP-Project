using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Dsh;

public enum ToolCategory { Read, Write, Shell, Meta }

public class ToolContext {
  public string Workspace { get; set; } = "";
  public int Depth { get; set; } = 0;
  public Action<FileChange> RecordChange { get; set; } = _ => { };
  public Scheduler? Scheduler { get; set; }
  public PluginEngine? Plugins { get; set; }
  public Func<AgentLoop>? MakeSubloop { get; set; } = null;
  public SandboxMode Sandbox { get; set; } = Settings.Shared.SandboxMode;

  public ToolContext() { }

  public ToolContext(ToolContext other) {
    Workspace = other.Workspace;
    Depth = other.Depth;
    RecordChange = other.RecordChange;
    Scheduler = other.Scheduler;
    Plugins = other.Plugins;
    MakeSubloop = other.MakeSubloop;
    Sandbox = other.Sandbox;
  }

  public string ResolveChecked(string path) => ResolveChecked(path, Workspace);

  public static string ResolveChecked(string path, string within) {
    string expanded = path.ExpandingTilde();
    string ws = ResolveExistingPrefix(within);
    string candidate = expanded.StartsWith("/", StringComparison.Ordinal)
        ? expanded
        : AppendComponent(ws, expanded);
    string resolved = ResolveExistingPrefix(candidate);
    string w = ws; string r = resolved;
    if (r != w && !r.StartsWith(w + "/", StringComparison.Ordinal))
      throw ToolError.Failed($"path escapes the workspace: {path}");
    return r;
  }

  private static string ResolveExistingPrefix(string path, int depth = 0) {
    if (depth >= 40) throw ToolError.Failed("too many symbolic links");
    string ancestor = StandardizePath(path);
    List<string> suffix = new List<string>();
    while (!PathExists(ancestor) && SymlinkTarget(ancestor) == null) {
      if (ancestor == "/") break;
      suffix.Insert(0, Path.GetFileName(ancestor));
      ancestor = Path.GetDirectoryName(ancestor) ?? "/";
    }
    string resolved;
    string? destination = SymlinkTarget(ancestor);
    if (destination != null) {
      string target = destination.StartsWith("/", StringComparison.Ordinal)
          ? destination
          : AppendComponent(Path.GetDirectoryName(ancestor) ?? "/", destination);
      resolved = ResolveExistingPrefix(target, depth + 1);
    } else {
      resolved = StandardizePath(RealPath(ancestor) ?? ancestor);
    }
    foreach (string component in suffix) resolved = AppendComponent(resolved, component);
    return StandardizePath(resolved);
  }

  public string ResolveExternal(string path) {
    string p = path.ExpandingTilde();
    if (p.StartsWith("/", StringComparison.Ordinal)) return StandardizePath(p);
    return StandardizePath(AppendComponent(Workspace, p));
  }

  private static bool PathExists(string path) => File.Exists(path) || Directory.Exists(path);

  private static string? SymlinkTarget(string path) {
    try { return File.ResolveLinkTarget(path, returnFinalTarget: false)?.LinkTarget; } catch { return null; }
  }

  private static string StandardizePath(string path) {
    try { path = Path.GetFullPath(path); } catch { }
    while (path.Length > 1 && path.EndsWith('/')) path = path.Substring(0, path.Length - 1);
    return path;
  }

  private static string AppendComponent(string path, string component)
      => path.EndsWith('/') ? path + component : path + "/" + component;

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
}

public class Tool {
  public ToolSpec Spec { get; set; }
  public ToolCategory Category { get; set; }
  public Func<JsonObject, ToolContext, Task<string>> Run { get; set; }

  public Tool(ToolSpec spec, ToolCategory category, Func<JsonObject, ToolContext, Task<string>> run) {
    Spec = spec;
    Category = category;
    Run = run;
  }
}

public static partial class Tools {
  public static List<Tool> All() => new() {
    Bash, Read, Write, Edit, Grep, Glob, WebFetch, WebSearch,
    ScheduleCreate, ScheduleList, ScheduleDelete, Subagent, PluginManager,
  };

  public static bool Category(ToolCategory c, Autonomy needsApproval) {
    switch (needsApproval, c) {
      case (Autonomy.Full, _): return false;
      case (Autonomy.AutoWrite, ToolCategory.Shell):
      case (Autonomy.AutoWrite, ToolCategory.Meta): return true;
      case (Autonomy.AutoWrite, _): return false;
      case (Autonomy.AutoRead, ToolCategory.Read): return false;
      case (Autonomy.AutoRead, _): return true;
      case (Autonomy.Ask, _): return true;
      default: return true;
    }
  }

  private static readonly HashSet<string> SkipDirs =
      new() { ".git", "node_modules", ".build", "DerivedData", ".dsh-proper" };

  private static string? TryResolve(ToolContext context, string full) {
    try { return context.ResolveChecked(full); } catch { return null; }
  }

  private static (List<(string Relative, string Full)> Paths, bool Exhausted) EnumeratedPaths(
      string root, ToolContext context, HashSet<string> skipDirs, int limit, DateTime deadline) {
    Enumerator state = new Enumerator(context, skipDirs, limit, deadline);
    if (!Directory.Exists(root)) return (state.Paths, false);
    state.Walk(root, "");
    return (state.Paths, state.Exhausted);
  }

  private sealed class Enumerator {
    public readonly List<(string Relative, string Full)> Paths = new();
    public bool Exhausted;
    private int _visited;
    private readonly ToolContext _context;
    private readonly HashSet<string> _skipDirs;
    private readonly int _limit;
    private readonly DateTime _deadline;

    public Enumerator(ToolContext context, HashSet<string> skipDirs, int limit, DateTime deadline) {
      _context = context;
      _skipDirs = skipDirs;
      _limit = limit;
      _deadline = deadline;
    }

    public bool Walk(string full, string rel) {
      try {
        foreach (string entry in Directory.EnumerateFileSystemEntries(full)) {
          _visited++;
          if (_visited > _limit || DateTime.UtcNow > _deadline) { Exhausted = true; return false; }
          string name = Path.GetFileName(entry);
          string childRel = rel.Length == 0 ? name : rel + "/" + name;
          if (_skipDirs.Contains(name) || childRel.Split('/').Any(c => _skipDirs.Contains(c))) {
            continue;
          }
          if (TryResolve(_context, entry) != null)
            Paths.Add((childRel, entry));
          if (Directory.Exists(entry) && !Walk(entry, childRel)) return false;
        }
      } catch { }
      return true;
    }
  }

  public static readonly Tool Bash = new(
      spec: new ToolSpec {
        Name = "bash",
        Description = "Run a shell command in the workspace. Returns stdout+stderr. Commands run in an OS sandbox: by default they can change files only in the workspace and temporary folders, and can't read credentials (~/.ssh, ~/.aws, Keychains, browser data).",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["command"] = new JsonObject { ["type"] = "string", ["description"] = "The command to run" },
            ["description"] = new JsonObject { ["type"] = "string", ["description"] = "One-line description of what this does" },
            ["timeout"] = new JsonObject { ["type"] = "integer", ["description"] = "Seconds before the command is killed (default 120)" },
            ["unsandboxed"] = new JsonObject {
              ["type"] = "boolean",
              ["description"] = "Run this one command outside the sandbox. Always asks the user, even at full autonomy. Use only when the sandbox blocked something the task truly needs (e.g. git push over SSH, installing into ~/), and say why in description.",
            },
          },
          ["required"] = new JsonArray("command"),
        },
      },
      category: ToolCategory.Shell,
      run: async (args, ctx) => {
        string cmd = args.Str("command") ?? throw ToolError.Missing("command");
        int timeout = Math.Min(Math.Max(args.Int("timeout") ?? 120, 1), 600);
        return await Shell.Run(cmd, cwd: ctx.Workspace, timeout: timeout,
              sandbox: SandboxPolicy.Current(ctx.Workspace, ctx.Sandbox));
      });

  public static readonly Tool Read = new(
      spec: new ToolSpec {
        Name = "read",
        Description = "Read a file with line numbers. Use offset/limit for large files.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["file_path"] = new JsonObject { ["type"] = "string" },
            ["offset"] = new JsonObject { ["type"] = "integer", ["description"] = "1-based line to start at" },
            ["limit"] = new JsonObject { ["type"] = "integer", ["description"] = "Max lines (default 400)" },
          },
          ["required"] = new JsonArray("file_path"),
        },
      },
      category: ToolCategory.Read,
      run: async (args, ctx) => {
        string p = args.Str("file_path") ?? throw ToolError.Missing("file_path");
        string path = ctx.ResolveChecked(p);
        int offset = Math.Max(1, args.Int("offset") ?? 1);
        int limit = Math.Min(Math.Max(args.Int("limit") ?? 400, 0), 2000);
        long size;
        try { size = new FileInfo(path).Length; } catch { throw ToolError.Failed($"cannot read {p}"); }
        if (size > 4_000_000) {
          return ReadWindow(path, offset, limit, size);
        }
        byte[] data;
        try { data = File.ReadAllBytes(path); } catch { throw ToolError.Failed($"cannot read {p}"); }
        if (data.AsSpan(0, Math.Min(8192, data.Length)).Contains((byte)0))
          throw ToolError.Failed("binary file; not text-decodable");
        string text = DecodeUtf8Strict(data) ?? Encoding.Latin1.GetString(data);
        string[] lines = text.Split('\n');
        if (text.EndsWith('\n') && lines.Length > 0)
          lines = lines.Take(lines.Length - 1).ToArray();
        if (offset > lines.Length)
          return $"(file has {lines.Length} lines; offset {offset} is past end)";
        int end = Math.Min(offset - 1 + limit, lines.Length);
        StringBuilder outp = new StringBuilder();
        for (int i = offset - 1; i < end; i++) outp.Append(CultureInfo.InvariantCulture, $"{i + 1}\t{lines[i]}\n");
        if (offset - 1 + limit < lines.Length)
          outp.Append($"({lines.Length - offset + 1 - limit} more lines)");
        return outp.ToString();
      });

  private static readonly Encoding Utf8Strict = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

  private static string? DecodeUtf8Strict(byte[] data) {
    try { return Utf8Strict.GetString(data); } catch (DecoderFallbackException) { return null; }
  }

  private static string ReadWindow(string path, int offset, int limit, long size) {
    FileStream handle;
    try { handle = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); } catch { throw ToolError.Failed($"cannot read {path}"); }
    using (handle) {
      byte[] pending = ReadChunk(handle, 8192);
      if (pending.AsSpan().Contains((byte)0))
        throw ToolError.Failed("binary file; not text-decodable");
      int lineNo = 0; int emitted = 0; long scanned = pending.Length;
      StringBuilder outp = new StringBuilder();
      int outGraphemes = 0;
      const int scanCap = 67_108_864;
      bool hitCap = false;
      void TakeLine(byte[] d, int start, int len) {
        lineNo++;
        if (lineNo < offset || emitted >= limit) return;
        string piece = string.Create(CultureInfo.InvariantCulture, $"{lineNo}\t{DecodeLine(d, start, len)}\n");
        outp.Append(piece);
        outGraphemes += Graphemes.Count(piece);
        emitted++;
      }
      while (scanned < scanCap) {
        int cursor = 0;
        int nl;
        while ((nl = Array.IndexOf(pending, (byte)0x0A, cursor)) >= 0) {
          TakeLine(pending, cursor, nl - cursor);
          cursor = nl + 1;
          if (outGraphemes > 200_000) break;
        }
        if (cursor > 0) pending = pending[cursor..];
        if (outGraphemes > 200_000 || scanned >= size) break;
        byte[] chunk = ReadChunk(handle, 262_144);
        if (chunk.Length == 0) break;
        scanned += chunk.Length;
        byte[] merged = new byte[pending.Length + chunk.Length];
        Buffer.BlockCopy(pending, 0, merged, 0, pending.Length);
        Buffer.BlockCopy(chunk, 0, merged, pending.Length, chunk.Length);
        pending = merged;
      }
      if (scanned < size && scanned >= scanCap) hitCap = true;
      if (pending.Length > 0 && outGraphemes <= 200_000) TakeLine(pending, 0, pending.Length);
      string outText = outp.ToString();
      if (outGraphemes > 200_000) outText = Graphemes.Prefix(outText, 200_000) + "\n(output truncated)";
      if (offset > lineNo)
        return $"(file has {lineNo}+ lines; offset {offset} is past end{(hitCap ? $" within first {scanCap} bytes" : "")})";
      string tail = "";
      if (lineNo - offset + 1 > emitted) tail = $"({lineNo - offset + 1 - emitted} more lines)\n";
      if (hitCap) tail += $"(scanned first {scanCap} of {size} bytes)\n";
      return outText.Length == 0 && tail.Length == 0 ? "(empty file)" : outText + tail;
    }
  }

  private static byte[] ReadChunk(Stream s, int len) {
    byte[] buf = new byte[len];
    int total = 0;
    while (total < len) {
      int n = s.Read(buf, total, len - total);
      if (n <= 0) break;
      total += n;
    }
    return total == len ? buf : buf[..total];
  }

  private static string DecodeLine(byte[] d, int start, int len) {
    Span<byte> slice = d.AsSpan(start, len);
    try { return Utf8Strict.GetString(slice); } catch (DecoderFallbackException) { return Encoding.Latin1.GetString(slice); }
  }

  public static readonly Tool Write = new(
      spec: new ToolSpec {
        Name = "write",
        Description = "Create or overwrite a file. Prefer edit for existing files.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["file_path"] = new JsonObject { ["type"] = "string" },
            ["content"] = new JsonObject { ["type"] = "string" },
          },
          ["required"] = new JsonArray("file_path", "content"),
        },
      },
      category: ToolCategory.Write,
      run: async (args, ctx) => {
        string? p = args.Str("file_path");
        string? content = args.Str("content");
        if (p == null || content == null) throw ToolError.Missing("file_path/content");
        string path = ctx.ResolveChecked(p);
        if (Directory.Exists(path))
          throw ToolError.Failed($"{p} resolves to a directory, not a file");
        bool existed = File.Exists(path);
        byte[] beforeData;
        try { beforeData = existed ? File.ReadAllBytes(path) : Array.Empty<byte>(); } catch { beforeData = Array.Empty<byte>(); }
        string before; bool restorable = true;
        string? decoded = DecodeUtf8Strict(beforeData);
        if (decoded != null) before = decoded;
        else if (beforeData.Length == 0) before = "";
        else { before = $"(non-UTF-8 content, {beforeData.Length} bytes)"; restorable = false; }
        string? dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        WriteAtomically(path, content);
        int added = DiffEngine.LineCount(content);
        ctx.RecordChange(new FileChange(path, before, content, ctx.Depth,
              created: !existed, restorable: restorable));
        return $"wrote {path} (+{added} lines)";
      });

  private static void WriteAtomically(string path, string content) {
    string tmp = path + ".tmp";
    File.WriteAllText(tmp, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    File.Move(tmp, path, overwrite: true);
  }

  public static readonly Tool Edit = new(
      spec: new ToolSpec {
        Name = "edit",
        Description = "Replace an exact string in a file. old_string must match exactly once unless replace_all.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["file_path"] = new JsonObject { ["type"] = "string" },
            ["old_string"] = new JsonObject { ["type"] = "string" },
            ["new_string"] = new JsonObject { ["type"] = "string" },
            ["replace_all"] = new JsonObject { ["type"] = "boolean" },
          },
          ["required"] = new JsonArray("file_path", "old_string", "new_string"),
        },
      },
      category: ToolCategory.Write,
      run: async (args, ctx) => {
        string? p = args.Str("file_path");
        string? old = args.Str("old_string");
        string? @new = args.Str("new_string");
        if (p == null || old == null || @new == null)
          throw ToolError.Missing("file_path/old_string/new_string");
        if (old.Length == 0) throw ToolError.Failed("old_string cannot be empty");
        string path = ctx.ResolveChecked(p);
        byte[] data;
        string text;
        try { data = File.ReadAllBytes(path); } catch { throw ToolError.Failed($"cannot read {p}"); }
        text = DecodeUtf8Strict(data) ?? throw ToolError.Failed($"cannot read {p}");
        int occurrences = 0;
        int idx = 0;
        while ((idx = text.IndexOf(old, idx, StringComparison.Ordinal)) >= 0) {
          occurrences++;
          idx += old.Length;
        }
        if (occurrences == 0) throw ToolError.Failed($"old_string not found in {p}");
        if (occurrences > 1 && !args.Bool("replace_all"))
          throw ToolError.Failed($"old_string matches {occurrences} times; make it unique or set replace_all");
        text = text.Replace(old, @new, StringComparison.Ordinal);
        WriteAtomically(path, text);
        ctx.RecordChange(new FileChange(path, DecodeUtf8Strict(data) ?? "", text, ctx.Depth,
              created: false, restorable: true));
        return $"edited {path} ({occurrences} replacement{(occurrences > 1 ? "s" : "")})";
      });

  public static readonly Tool Grep = new(
      spec: new ToolSpec {
        Name = "grep",
        Description = "Search file contents with a POSIX extended regex (grep -E). Faster than reading whole trees.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["pattern"] = new JsonObject { ["type"] = "string" },
            ["path"] = new JsonObject { ["type"] = "string", ["description"] = "Directory or file (default workspace)" },
            ["glob"] = new JsonObject { ["type"] = "string", ["description"] = "Filename filter like *.swift" },
            ["case_insensitive"] = new JsonObject { ["type"] = "boolean" },
          },
          ["required"] = new JsonArray("pattern"),
        },
      },
      category: ToolCategory.Read,
      run: async (args, ctx) => {
        string pat = args.Str("pattern") ?? throw ToolError.Missing("pattern");
        string root = ctx.ResolveChecked(args.Str("path") ?? ".");
        Regex? fileRx = args.Str("glob") is { } g ? Wildcard.Regex(g) : null;
        bool isDirectory = Directory.Exists(root);
        if (!isDirectory && !File.Exists(root)) return "no matches";
        DateTime deadline = DateTime.UtcNow.AddSeconds(20);
        List<(string Relative, string Full)> paths;
        bool exhausted = false;
        if (isDirectory) {
          (List<(string Relative, string Full)> Paths, bool Exhausted) result = EnumeratedPaths(root, ctx, SkipDirs, limit: 20_000, deadline);
          paths = result.Paths; exhausted = result.Exhausted;
        } else {
          paths = new List<(string, string)> { (Path.GetFileName(root), root) };
        }
        List<string> files = new List<string>();
        foreach ((string? relative, string? full) in paths) {
          if (DateTime.UtcNow > deadline) { exhausted = true; break; }
          if (TryResolve(ctx, full) == null) continue;
          if (Directory.Exists(full)) continue;
          string name = Path.GetFileName(relative);
          if (fileRx != null && !fileRx.IsMatch(name)) continue;
          files.Add(relative);
        }
        if (files.Count == 0) return "no matches";
        HashSet<string> known = new HashSet<string>(files, StringComparer.Ordinal);
        List<string> baseArgs = new List<string> { "-E", "-n", "-H", "-I", "--binary-files=without-match" };
        if (args.Bool("case_insensitive")) baseArgs.Add("-i");
        string? cwd = isDirectory ? root : Path.GetDirectoryName(root);
        List<string> matches = new List<string>();
        bool limited = false;
        List<string> batch = new List<string>();
        int batchBytes = 0;
        async Task Flush() {
          if (batch.Count == 0) return;
          double remaining = Math.Max(1, (deadline - DateTime.UtcNow).TotalSeconds);
          Shell.ProcessResult result = await Shell.CaptureAsync(
                "/usr/bin/grep",
                baseArgs.Concat(new[] { "-e", pat, "--" }).Concat(batch).ToList(),
                timeout: remaining, cwd: cwd, maxOutputBytes: 4_000_000);
          batch.Clear(); batchBytes = 0;
          if (result.TimedOut) throw ToolError.Failed("grep exceeded 20s");
          if (result.Status == 2) {
            string detail = result.Stderr.Trim();
            throw ToolError.Failed(detail.Length == 0 ? "invalid pattern" : detail);
          }
          foreach (string line in result.Stdout.Split('\n', StringSplitOptions.RemoveEmptyEntries)) {
            (string Path, string LineNo, string Text)? sp = SplitGrepLine(line, known);
            if (sp == null) continue;
            matches.Add($"{sp.Value.Path}:{sp.Value.LineNo}: {Graphemes.Prefix(sp.Value.Text, 300)}");
            if (matches.Count >= 200) { limited = true; return; }
          }
          if (result.OutputLimited) limited = true;
        }
        foreach (string f in files) {
          if (DateTime.UtcNow > deadline) { exhausted = true; break; }
          if (matches.Count >= 200) { limited = true; break; }
          batch.Add(f);
          batchBytes += Encoding.UTF8.GetByteCount(f) + 1;
          if (batchBytes > 180_000) await Flush();
        }
        if (matches.Count < 200) await Flush();
        string note = limited ? "\n(truncated at 200 matches)"
              : exhausted ? "\n(search budget exhausted; narrow the path or pattern)" : "";
        return matches.Count == 0 ? "no matches" : string.Join("\n", matches) + note;
      });

  private static (string Path, string LineNo, string Text)? SplitGrepLine(string line, HashSet<string> known) {
    int idx = 0;
    while (idx < line.Length) {
      if (line[idx] != ':') { idx++; continue; }
      string candidate = line.Substring(0, idx);
      if (known.Contains(candidate)) {
        int j = idx + 1;
        int digitsStart = j;
        while (j < line.Length && char.IsNumber(line[j])) j++;
        if (j > digitsStart && j < line.Length && line[j] == ':')
          return (candidate, line.Substring(digitsStart, j - digitsStart), line.Substring(j + 1));
      }
      idx++;
    }
    return null;
  }

  public static readonly Tool Glob = new(
      spec: new ToolSpec {
        Name = "glob",
        Description = "Find files by wildcard pattern, e.g. **/*.swift",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["pattern"] = new JsonObject { ["type"] = "string" },
            ["path"] = new JsonObject { ["type"] = "string", ["description"] = "Root directory (default workspace)" },
          },
          ["required"] = new JsonArray("pattern"),
        },
      },
      category: ToolCategory.Read,
      run: async (args, ctx) => {
        string pat = args.Str("pattern") ?? throw ToolError.Missing("pattern");
        string root = ctx.ResolveChecked(args.Str("path") ?? ".");
        Regex rx = Wildcard.Regex(pat);
        List<string> found = new List<string>();
        List<(string Relative, string Full)> paths = EnumeratedPaths(root, ctx, SkipDirs, limit: 20_000, DateTime.UtcNow.AddSeconds(20)).Paths;
        foreach ((string? relative, string _) in paths) {
          if (rx.IsMatch(relative)) {
            found.Add(relative);
            if (found.Count >= 500) break;
          }
        }
        return found.Count == 0
              ? "no files match"
              : string.Join("\n", found.OrderBy(f => f, StringComparer.Ordinal));
      });

  public static readonly Tool WebFetch = new(
      spec: new ToolSpec {
        Name = "web_fetch",
        Description = "Fetch a URL and return its text content.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["url"] = new JsonObject { ["type"] = "string" },
            ["raw"] = new JsonObject { ["type"] = "boolean", ["description"] = "Return raw HTML" },
          },
          ["required"] = new JsonArray("url"),
        },
      },
      category: ToolCategory.Read,
      run: async (args, _) => {
        string? u = args.Str("url");
        if (u == null || !Uri.TryCreate(u, UriKind.RelativeOrAbsolute, out Uri? url))
          throw ToolError.Missing("url");
        if (!url.IsAbsoluteUri)
          throw ToolError.Failed("only http/https URLs without credentials are allowed");
        WebResponse response = await FetchPinned(url, cap: 2_000_000);
        if (response.Status is < 200 or >= 300)
          throw ToolError.Failed($"HTTP {response.Status} from {response.Url.AbsoluteUri}");
        string text = response.Body;
        bool isHTML = (response.Headers.TryGetValue("content-type", out string? ct) ? ct : "").Contains("html");
        if (isHTML && !args.Bool("raw")) text = WebText.HtmlToText(text);
        if (Graphemes.Count(text) > 50_000) text = Graphemes.Prefix(text, 50_000) + "\n(truncated)";
        return text.Length == 0 ? "(empty response)" : text;
      });

  public static readonly Tool WebSearch = new(
      spec: new ToolSpec {
        Name = "web_search",
        Description = "Search the web (DuckDuckGo). Returns titles, URLs, snippets.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["query"] = new JsonObject { ["type"] = "string" },
            ["limit"] = new JsonObject { ["type"] = "integer" },
          },
          ["required"] = new JsonArray("query"),
        },
      },
      category: ToolCategory.Read,
      run: async (args, _) => {
        string q = args.Str("query") ?? throw ToolError.Missing("query");
        return await WebText.Search(q, Math.Min(Math.Max(args.Int("limit") ?? 8, 1), 15));
      });

  public static readonly Tool ScheduleCreate = new(
      spec: new ToolSpec {
        Name = "schedule_create",
        Description = "Create a recurring or one-shot automation task that runs a prompt on schedule.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["title"] = new JsonObject { ["type"] = "string" },
            ["prompt"] = new JsonObject { ["type"] = "string", ["description"] = "The prompt that runs each time" },
            ["interval_seconds"] = new JsonObject { ["type"] = "integer" },
            ["daily"] = new JsonObject {
              ["type"] = "object",
              ["properties"] = new JsonObject {
                ["time"] = new JsonObject { ["type"] = "string" },
                ["time_zone"] = new JsonObject { ["type"] = "string" },
              },
            },
            ["weekly"] = new JsonObject {
              ["type"] = "object",
              ["properties"] = new JsonObject {
                ["time"] = new JsonObject { ["type"] = "string" },
                ["time_zone"] = new JsonObject { ["type"] = "string" },
                ["weekdays"] = new JsonObject {
                  ["type"] = "array",
                  ["items"] = new JsonObject { ["type"] = "integer" },
                  ["description"] = "Required: 1-7, 1=Sunday",
                },
              },
              ["required"] = new JsonArray("time", "weekdays"),
            },
            ["at"] = new JsonObject { ["type"] = "string", ["description"] = "ISO8601 one-shot time" },
          },
          ["required"] = new JsonArray("title", "prompt"),
        },
      },
      category: ToolCategory.Meta,
      run: async (args, ctx) => {
        if (ctx.Scheduler is not { } sched) throw ToolError.Failed("scheduler unavailable");
        string? title = args.Str("title");
        string? prompt = args.Str("prompt");
        if (title == null || prompt == null) throw ToolError.Missing("title/prompt");
        int kinds = 0;
        if (args.Int("interval_seconds") != null) kinds++;
        if (args.ContainsKey("weekly")) kinds++;
        if (args.ContainsKey("daily")) kinds++;
        if (args.Str("at") != null) kinds++;
        if (kinds != 1) throw ToolError.Failed("specify exactly one of: interval_seconds, daily, weekly, at");
        List<AutomationTask> created = new List<AutomationTask>();
        if (args.Int("interval_seconds") is int sec) {
          if (sec < 60) throw ToolError.Failed("interval_seconds must be >= 60");
          created.Add(sched.Add(title, prompt, ctx.Workspace, new Schedule.Interval(sec)));
        }
        if (args.ContainsKey("weekly")) {
          if (args.Obj("weekly") is not { } w) throw ToolError.Failed("weekly must be an object");
          string t = w.Str("time") ?? throw ToolError.Failed("weekly.time is required (HH:MM)");
          (int h, int m) = ParseTime(t);
          List<int> weekdays = new List<int>();
          if (w.Arr("weekdays") is { } arr)
            foreach (JsonNode? v in arr)
              if (v is JsonValue jv) {
                if (jv.TryGetValue<int>(out int iv)) weekdays.Add(iv);
                else if (jv.TryGetValue<double>(out double dv)) weekdays.Add((int)dv);
              }
          if (weekdays.Count == 0 || !weekdays.All(wd => wd is >= 1 and <= 7))
            throw ToolError.Failed("weekly.weekdays is required and must be in 1...7 (1=Sunday)");
          foreach (int wd in weekdays.Distinct().OrderBy(x => x))
            created.Add(sched.Add(title, prompt, ctx.Workspace,
                  new Schedule.Weekly(wd, h, m, w.Str("time_zone") ?? TimeZoneInfo.Local.Id)));
        }
        if (args.ContainsKey("daily")) {
          if (args.Obj("daily") is not { } d) throw ToolError.Failed("daily must be an object");
          string t = d.Str("time") ?? throw ToolError.Failed("daily.time is required (HH:MM)");
          (int h, int m) = ParseTime(t);
          created.Add(sched.Add(title, prompt, ctx.Workspace,
                new Schedule.Daily(h, m, d.Str("time_zone") ?? TimeZoneInfo.Local.Id)));
        }
        if (args.Str("at") is { } at) {
          if (!TryParseIso8601(at, out DateTimeOffset when)) throw ToolError.Failed("at must be ISO8601");
          created.Add(sched.Add(title, prompt, ctx.Workspace, new Schedule.Once(when)));
        }
        if (created.Count == 0) throw ToolError.Failed("need one of: interval_seconds, daily, weekly, at");
        AutomationTask first = created[0];
        return $"Created '{title}', {first.Schedule.Summary}. Task id {Upper(first.Id)}."
              + (created.Count > 1 ? $" ({created.Count} tasks, one per weekday)" : "");
      });

  public static readonly Tool ScheduleList = new(
      spec: new ToolSpec {
        Name = "schedule_list",
        Description = "List automation tasks.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject(),
        },
      },
      category: ToolCategory.Read,
      run: async (args, ctx) => {
        if (ctx.Scheduler is not { } sched) throw ToolError.Failed("scheduler unavailable");
        List<AutomationTask> tasks = sched.Tasks;
        if (tasks.Count == 0) return "no scheduled tasks";
        return string.Join("\n", tasks.Select(t =>
              $"{(t.Enabled ? "on " : "off")} {t.Title} | {t.Schedule.Summary} | next: {(t.NextFire.HasValue ? DescribeDate(t.NextFire.Value) : "-")} | {t.Runs.Count} runs | id {Upper(t.Id)}"));
      });

  public static readonly Tool ScheduleDelete = new(
      spec: new ToolSpec {
        Name = "schedule_delete",
        Description = "Delete an automation task by id.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject { ["id"] = new JsonObject { ["type"] = "string" } },
          ["required"] = new JsonArray("id"),
        },
      },
      category: ToolCategory.Meta,
      run: async (args, ctx) => {
        if (ctx.Scheduler is not { } sched || args.Str("id") is not { } id || !Guid.TryParse(id, out Guid uuid))
          throw ToolError.Missing("id");
        if (!sched.Remove(uuid))
          throw ToolError.Failed($"no scheduled task with id {Upper(uuid)}");
        return "deleted";
      });

  private static (int Hour, int Minute) ParseTime(string t) {
    List<int?> parts = t.Split(':')
        .Select(s => int.TryParse(s, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int v) ? v : (int?)null)
        .ToList();
    if (parts.Count == 2 && parts[0] is int h && parts[1] is int m &&
        h is >= 0 and <= 23 && m is >= 0 and <= 59)
      return (h, m);
    throw ToolError.Failed($"time must be HH:MM (00:00-23:59), got {t}");
  }

  private static bool TryParseIso8601(string s, out DateTimeOffset value) {
    value = default;
    if (!Regex.IsMatch(s, @"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}(\.\d+)?(Z|[+-]\d{2}:\d{2})$"))
      return false;
    return DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture,
        DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out value);
  }

  private static string Upper(Guid id) => id.ToString("D").ToUpperInvariant();

  private static string DescribeDate(DateTimeOffset d)
      => d.ToString("yyyy-MM-dd HH:mm:ss ", CultureInfo.InvariantCulture)
         + d.ToString("zzz", CultureInfo.InvariantCulture).Replace(":", "");

  public static readonly Tool Subagent = new(
      spec: new ToolSpec {
        Name = "subagent",
        Description = "Spawn a child agent with its own prompt and tool access. Returns its final answer. Use for parallelizable independent work.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["prompt"] = new JsonObject { ["type"] = "string" },
            ["max_turns"] = new JsonObject { ["type"] = "integer", ["description"] = "Default 15" },
          },
          ["required"] = new JsonArray("prompt"),
        },
      },
      category: ToolCategory.Meta,
      run: async (args, ctx) => {
        string prompt = args.Str("prompt") ?? throw ToolError.Missing("prompt");
        if (ctx.Depth >= 1) throw ToolError.Failed("subagents cannot spawn subagents");
        if (ctx.MakeSubloop is not { } make) throw ToolError.Failed("subagent unavailable");
        ToolContext sub = new ToolContext(ctx) { Depth = ctx.Depth + 1, RecordChange = ctx.RecordChange };
        AgentLoop loop = make();
        return await loop.RunHeadless(prompt, sub, Math.Min(args.Int("max_turns") ?? 15, 40));
      });

  public static readonly Tool PluginManager = new(
      spec: new ToolSpec {
        Name = "plugin_manager",
        Description = "Manage plugins: list, install_bundle (from a local dir), enable, disable, uninstall.",
        Parameters = new JsonObject {
          ["type"] = "object",
          ["properties"] = new JsonObject {
            ["action"] = new JsonObject {
              ["type"] = "string",
              ["enum"] = new JsonArray("list", "install_bundle", "enable", "disable", "uninstall"),
            },
            ["name"] = new JsonObject { ["type"] = "string", ["description"] = "plugin id for enable/disable/uninstall" },
            ["path"] = new JsonObject { ["type"] = "string", ["description"] = "source dir for install_bundle" },
          },
          ["required"] = new JsonArray("action"),
        },
      },
      category: ToolCategory.Meta,
      run: async (args, ctx) => {
        if (ctx.Plugins is not { } pe || args.Str("action") is not { } action)
          throw ToolError.Missing("action");
        switch (action) {
          case "list":
            return pe.DescribeForAgent();
          case "install_bundle": {
              string p = args.Str("path") ?? throw ToolError.Missing("path");
              return pe.Install(new Uri(ctx.ResolveExternal(p)));
            }
          case "enable":
          case "disable": {
              string n = args.Str("name") ?? throw ToolError.Missing("name");
              pe.SetEnabled(n, action == "enable");
              return $"{action}d {n}";
            }
          case "uninstall": {
              string n = args.Str("name") ?? throw ToolError.Missing("name");
              pe.Uninstall(n);
              return $"uninstalled {n}";
            }
          default:
            throw ToolError.Failed($"unknown action {action}");
        }
      });
}
