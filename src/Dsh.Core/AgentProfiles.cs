using System.Globalization;

namespace Dsh;

public static class AgentProfiles {
  private static readonly Profile FallbackProfile = new() {
    Id = "fallback",
    Order = 999,
    PersonaPrefix = "You are a careful coding assistant.",
    PersonaComplete = false,
    InstructionsMaxBytes = null,
    HasTimeContext = false,
    Plugins = new List<PluginRow>(),
    NativeTools = new HashSet<string> { "read", "grep", "glob" },
    UnsupportedTools = new List<string>(),
    RawYAML = "",
  };

  private static string YamlSource(string name) {
    string file = name + ".patch.yml";
    foreach (string? dir in new[]
    {
      Path.Combine(AppContext.BaseDirectory, "Resources", "AgentProfiles"),
      Path.Combine(Settings.SupportDir, "Resources", "AgentProfiles"),
    }) {
      try {
        string path = Path.Combine(dir, file);
        if (File.Exists(path)) return File.ReadAllText(path);
      } catch { }
    }
    return name switch {
      "standard" => AgentProfileYAML.Standard,
      "minimal" => AgentProfileYAML.Minimal,
      "ptc" => AgentProfileYAML.Ptc,
      _ => AgentProfileYAML.Cordis,
    };
  }

  public static readonly List<Profile> All = LoadAll();

  private static List<Profile> LoadAll() {
    string[] raws = new[] { YamlSource("standard"), YamlSource("minimal"), YamlSource("ptc"), YamlSource("cordis") };
    List<Profile> profiles = raws
        .Select(raw => Parse(raw))
        .Where(p => p != null)
        .Select(p => p!)
        .OrderBy(p => p.Order)
        .ToList();
    if (profiles.Count == 0) profiles.Add(FallbackProfile);
    return profiles;
  }

  public static Profile Profile(string id) =>
      All.FirstOrDefault(p => p.Id == id)
      ?? All.FirstOrDefault(p => p.Id == "standard")
      ?? FallbackProfile;

  public static Profile? Parse(string yaml) {
    YVal? doc = YMini.Parse(yaml);
    if (doc is not YVal.Seq top || top.Items.Count == 0) return null;
    if (top.Items[0] is not YVal.Map first) return null;
    if (FirstPair(first.Pairs, "insert") is not YVal.Seq rows || rows.Items.Count == 0) return null;
    if (rows.Items[0] is not YVal.Map preset) return null;
    if (FirstPair(preset.Pairs, "config") is not YVal.Map cfgMap) return null;
    if (!cfgMap.Pairs.Any(p => p.Key == "id")) return null;
    Dictionary<string, YVal> cfg = LastWins(cfgMap.Pairs);
    string? id = cfg.String("id");
    int? order = cfg.Int("order");
    if (id == null || order == null) return null;
    if (cfg.Value("plugins") is not YVal.Seq pluginVals) return null;
    List<PluginRow> plugins = pluginVals.Items.Select(ParseRow).Where(r => r != null).Select(r => r!).ToList();
    PluginRow? Row(string rid) => plugins.FirstOrDefault(r => r.Id == rid);
    bool Enabled(string rid) => Row(rid) is { } r && !r.Disabled;
    Dictionary<string, YVal> personaCfg = Row("persona")?.Config?.MapPairs ?? new Dictionary<string, YVal>();
    Dictionary<string, YVal> fsCfg = Row("tool-fs")?.Config?.MapPairs ?? new Dictionary<string, YVal>();
    Dictionary<string, YVal> webCfg = Row("tool-web")?.Config?.MapPairs ?? new Dictionary<string, YVal>();
    HashSet<string> tools = new HashSet<string>();
    List<string> unsupported = new List<string>();
    static bool Flag(Dictionary<string, YVal> m, string k) {
      if (!m.TryGetValue(k, out YVal? v)) return true;
      switch (v) {
        case YVal.Bool b: return b.Value;
        case YVal.String s:
          switch (s.Value.ToLowerInvariant()) {
            case "true": return true;
            case "false": return false;
            default: return false;
          }
        case YVal.Int n: return n.Value != 0;
        default: return false;
      }
    }
    if (Enabled("tool-bash") || Enabled("tool-pwsh")) tools.Add("bash");
    if (Row("persistent-shell") is { } persist && !persist.Disabled) tools.Add("bash");
    if (Enabled("tool-fs")) {
      if (Flag(fsCfg, "read")) tools.Add("read");
      if (Flag(fsCfg, "write")) tools.Add("write");
      if (Flag(fsCfg, "edit")) tools.Add("edit");
    }
    if (Enabled("tool-fs-search")) { tools.Add("grep"); tools.Add("glob"); }
    if (Enabled("tool-schedule")) {
      tools.Add("schedule_create"); tools.Add("schedule_list"); tools.Add("schedule_delete");
    }
    if (Row("delegation") is { } delegation && !delegation.Disabled &&
        delegation.Children.Any(c => c.Id == "tool-subagent" && !c.Disabled)) {
      tools.Add("subagent");
    }
    if (Enabled("tool-web")) {
      if (Flag(webCfg, "fetch")) tools.Add("web_fetch");
      if (Flag(webCfg, "search")) tools.Add("web_search");
    }
    if (Enabled("tool-plugin-manager") || Enabled("tool-plugin-market")) {
      tools.Add("plugin_manager");
    }
    HashSet<string> toolish = new HashSet<string> {
      "tool-jobs", "command-goal", "tool-goal",
      "tool-ask-user", "tool-todo", "tool-executor-ptc", "tool-cordis",
      "tool-workflow", "workflow-ptc", "tool-subagent-fork",
      "tool-subagent-control", "compaction", "compaction-basic",
      "command-compact", "tool-result-pruner",
    };
    void Collect(List<PluginRow> rows) {
      foreach (PluginRow r in rows) {
        if (!r.Disabled && toolish.Contains(r.Id)) unsupported.Add(r.Id);
        if (UnknownGate(r.DisabledExpr) is { } gate)
          unsupported.Add($"{r.Id} (unknown gate: {gate})");
        Collect(r.Children);
      }
    }
    Collect(plugins);
    string? personaPrefix = null;
    if (personaCfg.TryGetValue("prefix", out YVal? prefixVal)) personaPrefix = prefixVal.StringValue;
    bool personaComplete = false;
    if (personaCfg.TryGetValue("complete", out YVal? completeVal) && completeVal.BoolValue is { } bc)
      personaComplete = bc;
    int? instructionsMaxBytes = null;
    if (Row("agent-instructions")?.Config?.MapPairs is { } instrCfg &&
        instrCfg.TryGetValue("maxBytes", out YVal? maxBytesVal))
      instructionsMaxBytes = maxBytesVal.IntValue;
    return new Profile {
      Id = id,
      Order = order.Value,
      PersonaPrefix = personaPrefix ?? "",
      PersonaComplete = personaComplete,
      InstructionsMaxBytes = instructionsMaxBytes,
      HasTimeContext = Enabled("time-context"),
      Plugins = plugins,
      NativeTools = tools,
      UnsupportedTools = unsupported.OrderBy(s => s, StringComparer.Ordinal).ToList(),
      RawYAML = yaml,
    };
  }

  public static string CapabilitySummary(Profile p) {
    List<string> parts = new List<string>();
    HashSet<string> t = p.NativeTools;
    if (t.Contains("bash")) parts.Add("shell");
    List<string> rw = new[] { "read", "write", "edit" }.Where(t.Contains).ToList();
    if (rw.Count > 0) parts.Add(string.Join("/", rw));
    if (t.Contains("grep")) parts.Add("search");
    if (t.Contains("web_fetch")) parts.Add("web");
    if (t.Contains("schedule_create")) parts.Add("schedule");
    if (t.Contains("subagent")) parts.Add("subagent");
    if (t.Contains("plugin_manager")) parts.Add("plugins");
    if (parts.Count == 0) parts.Add("shell only");
    return string.Join(", ", parts);
  }

  private static PluginRow? ParseRow(YVal v) {
    if (v is not YVal.Map map) return null;
    string Str(string k) => FirstPair(map.Pairs, k)?.StringValue ?? "";
    string id = Str("id");
    if (id.Length == 0) return null;
    string name = Str("name");
    YVal? disabledValue = FirstPair(map.Pairs, "disabled");
    bool disabled = EvaluateDisabled(disabledValue);
    YVal? config = FirstPair(map.Pairs, "config");
    List<PluginRow> children = new List<PluginRow>();
    if (config is YVal.Seq items)
      children = items.Items.Select(ParseRow).Where(c => c != null).Select(c => c!).ToList();
    return new PluginRow {
      Id = id,
      Name = name,
      Disabled = disabled,
      DisabledExpr = disabledValue,
      Config = config,
      Children = children,
    };
  }

  public static bool EvaluateDisabled(YVal? v) {
    switch (v) {
      case null: return false;
      case YVal.Bool b: return b.Value;
      case YVal.String s: {
          string expr = s.Value;
          if (expr.StartsWith("!!js", StringComparison.Ordinal))
            expr = WsTrim.Trim(expr.Substring(4));
          if (expr.Length >= 2) {
            char f = expr[0]; char l = expr[^1];
            if ((f == '"' && l == '"') || (f == '\'' && l == '\''))
              expr = expr.Substring(1, expr.Length - 2);
          }
          if (expr == "true") return true;
          if (expr == "false") return false;
          if (expr == "process.platform === 'win32'") return false;
          if (expr == "process.platform !== 'win32'") return true;
          if (expr == "!ctx.get('profileContext')") return false;
          return true;
        }
      default: return true;
    }
  }

  public static string? UnknownGate(YVal? v) {
    if (v is not YVal.String s) return null;
    string expr = s.Value;
    if (expr.StartsWith("!!js", StringComparison.Ordinal))
      expr = WsTrim.Trim(expr.Substring(4));
    if (expr.Length >= 2) {
      char f = expr[0]; char l = expr[^1];
      if ((f == '"' && l == '"') || (f == '\'' && l == '\''))
        expr = expr.Substring(1, expr.Length - 2);
    }
    HashSet<string> known = new HashSet<string> {
      "true", "false",
      "process.platform === 'win32'", "process.platform !== 'win32'",
      "!ctx.get('profileContext')",
    };
    return known.Contains(expr) ? null : expr;
  }

  private static YVal? FirstPair(List<(string Key, YVal Value)> pairs, string key) {
    foreach ((string Key, YVal Value) p in pairs)
      if (p.Key == key) return p.Value;
    return null;
  }

  private static Dictionary<string, YVal> LastWins(List<(string Key, YVal Value)> pairs) {
    Dictionary<string, YVal> d = new Dictionary<string, YVal>();
    foreach ((string Key, YVal Value) p in pairs) d[p.Key] = p.Value;
    return d;
  }
}

public sealed record PluginRow {
  public string Id { get; set; } = "";
  public string Name { get; set; } = "";
  public bool Disabled { get; set; }
  public YVal? DisabledExpr { get; set; } = null;
  public YVal? Config { get; set; }
  public List<PluginRow> Children { get; set; } = new();
}

public sealed record Profile {
  public string Id { get; set; } = "";
  public int Order { get; set; }
  public string PersonaPrefix { get; set; } = "";
  public bool PersonaComplete { get; set; }
  public int? InstructionsMaxBytes { get; set; }
  public bool HasTimeContext { get; set; }
  public List<PluginRow> Plugins { get; set; } = new();
  public HashSet<string> NativeTools { get; set; } = new();
  public List<string> UnsupportedTools { get; set; } = new();
  public string RawYAML { get; set; } = "";
}

public abstract record YVal {
  public sealed record String(string Value) : YVal;
  public sealed record Bool(bool Value) : YVal;
  public sealed record Int(int Value) : YVal;
  public sealed record Seq(List<YVal> Items) : YVal;
  public sealed record Map(List<(string Key, YVal Value)> Pairs) : YVal;

  public string StringValue => this switch {
    String s => s.Value,
    Bool b => b.Value ? "true" : "false",
    Int n => n.Value.ToString(CultureInfo.InvariantCulture),
    _ => "",
  };
  public bool? BoolValue => this is Bool b ? b.Value : null;
  public int? IntValue => this is Int i ? i.Value : null;
  public Dictionary<string, YVal> MapPairs {
    get {
      if (this is not Map m) return new Dictionary<string, YVal>();
      Dictionary<string, YVal> d = new Dictionary<string, YVal>();
      foreach ((string Key, YVal Value) p in m.Pairs) d[p.Key] = p.Value;
      return d;
    }
  }
  public string? Str(string k) => MapPairs.TryGetValue(k, out YVal? v) ? v.StringValue : null;
}

public static class YValDictionaryExtensions {
  public static string? String(this Dictionary<string, YVal> d, string k)
      => d.TryGetValue(k, out YVal? v) && v is YVal.String s ? s.Value : null;

  public static int? Int(this Dictionary<string, YVal> d, string k)
      => d.TryGetValue(k, out YVal? v) && v is YVal.Int i ? i.Value : null;

  public static YVal? Value(this Dictionary<string, YVal> d, string k)
      => d.TryGetValue(k, out YVal? v) ? v : null;
}

public static class YMini {
  public static YVal? Parse(string text) {
    Parser p = new Parser(text.Split('\n'));
    return p.ParseBlock(minIndent: 0);
  }

  private sealed class Parser {
    private readonly string[] lines;
    private int i = 0;

    public Parser(string[] lines) { this.lines = lines; }

    private (int Indent, string Text)? Peek() {
      int j = i;
      while (j < lines.Length) {
        string raw = lines[j];
        string t = WsTrim.Trim(raw);
        if (t.Length == 0 || t.StartsWith("#")) { j++; continue; }
        return (IndentOf(raw), t);
      }
      return null;
    }

    public YVal? ParseBlock(int minIndent) {
      if (Peek() is not { } n || n.Indent < minIndent) return null;
      if (n.Text == "-" || n.Text.StartsWith("- ")) return ParseSeq(n.Indent);
      return ParseMap(n.Indent);
    }

    private static int? PairColon(string s) {
      char? quote = null;
      for (int idx = 0; idx < s.Length; idx++) {
        char c = s[idx];
        if (quote.HasValue) {
          if (c == quote.Value) quote = null;
        } else if (c == '"' || c == '\'') {
          quote = c;
        } else if (c == ':') {
          if (idx + 1 == s.Length || s[idx + 1] == ' ') return idx;
        }
      }
      return null;
    }

    private YVal ParseMap(int indent) {
      List<(string Key, YVal Value)> pairs = new List<(string Key, YVal Value)>();
      while (Peek() is { } n && n.Indent == indent && !n.Text.StartsWith("- ") && n.Text != "-") {
        i = AdvancePastComments(i);
        string raw = lines[i]; i++;
        string t = WsTrim.Trim(raw);
        if (PairColon(t) is not { } ci) continue;
        string key = WsTrim.Trim(t[..ci]);
        string rest = WsTrim.Trim(t[(ci + 1)..]);
        if (rest.Length == 0) {
          if (Peek() is { } c && c.Indent > indent)
            pairs.Add((key, ParseBlock(c.Indent) ?? new YVal.String("")));
          else
            pairs.Add((key, new YVal.String("")));
        } else if (rest is "|" or "|-" or ">" or ">-") {
          pairs.Add((key, ParseLiteral(rest, parentIndent: indent)));
        } else {
          pairs.Add((key, Scalar(rest)));
        }
      }
      return new YVal.Map(pairs);
    }

    private YVal ParseSeq(int indent) {
      List<YVal> items = new List<YVal>();
      while (Peek() is { } n && n.Indent == indent && (n.Text == "-" || n.Text.StartsWith("- "))) {
        i = AdvancePastComments(i);
        string raw = lines[i]; i++;
        string t = WsTrim.Trim(raw);
        string rest = t == "-" ? "" : t.Substring(2);
        if (rest.Length == 0) {
          if (Peek() is { } c && c.Indent > indent)
            items.Add(ParseBlock(c.Indent) ?? new YVal.String(""));
          else
            items.Add(new YVal.String(""));
          continue;
        }
        if (PairColon(rest) is { } ci) {
          string key = WsTrim.Trim(rest[..ci]);
          if (key.Length > 0 && (!key.Contains(' ') || key.StartsWith("\"") || key.StartsWith("'"))) {
            List<(string Key, YVal Value)> pairs = new List<(string Key, YVal Value)>();
            string v = WsTrim.Trim(rest[(ci + 1)..]);
            if (v.Length == 0) {
              if (Peek() is { } c && c.Indent > indent)
                pairs.Add((key, ParseBlock(c.Indent) ?? new YVal.String("")));
              else
                pairs.Add((key, new YVal.String("")));
            } else if (v is "|" or "|-" or ">" or ">-") {
              pairs.Add((key, ParseLiteral(v, parentIndent: indent + 2)));
            } else {
              pairs.Add((key, Scalar(v)));
            }
            if (Peek() is { } p && p.Indent > indent && ParseContinuation(p.Indent) is { } m)
              pairs.AddRange(m);
            items.Add(new YVal.Map(pairs));
            continue;
          }
        }
        items.Add(Scalar(rest));
      }
      return new YVal.Seq(items);
    }

    private List<(string Key, YVal Value)>? ParseContinuation(int indent) {
      if (Peek() is not { } n || n.Indent != indent || n.Text.StartsWith("- ")) return null;
      if (ParseMap(indent) is YVal.Map m) return m.Pairs;
      return null;
    }

    private YVal ParseLiteral(string style, int parentIndent) {
      List<string> buf = new List<string>();
      int? litIndent = null;
      while (i < lines.Length) {
        string raw = lines[i];
        string t = WsTrim.Trim(raw);
        if (t.Length == 0) { buf.Add(""); i++; continue; }
        int ind = IndentOf(raw);
        if (ind <= parentIndent) break;
        litIndent ??= ind;
        buf.Add(raw.Substring(Math.Min(litIndent.Value, raw.Length)));
        i++;
      }
      while (buf.Count > 0 && buf[^1] == "") buf.RemoveAt(buf.Count - 1);
      if (style.StartsWith(">")) {
        string outText = "";
        bool prevBlank = true;
        for (int k = 0; k < buf.Count; k++) {
          string line = buf[k];
          if (line.Length == 0) { outText += "\n"; prevBlank = true; continue; }
          if (k > 0 && !prevBlank) outText += " ";
          outText += line; prevBlank = false;
        }
        return new YVal.String(outText);
      }
      return new YVal.String(string.Join("\n", buf));
    }

    private static int IndentOf(string s) {
      int n = 0;
      foreach (char c in s) { if (c == ' ') n++; else break; }
      return n;
    }

    private int AdvancePastComments(int j) {
      int k = j;
      while (k < lines.Length) {
        string t = WsTrim.Trim(lines[k]);
        if (t.Length == 0 || t.StartsWith("#")) { k++; continue; }
        break;
      }
      return k;
    }

    private static YVal Scalar(string s) {
      string v = s;
      if ((v.StartsWith("\"") && v.EndsWith("\"") && v.Length >= 2) ||
          (v.StartsWith("'") && v.EndsWith("'") && v.Length >= 2)) {
        return new YVal.String(v.Substring(1, v.Length - 2));
      }
      if (v == "true") return new YVal.Bool(true);
      if (v == "false") return new YVal.Bool(false);
      if (int.TryParse(v, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int n))
        return new YVal.Int(n);
      return new YVal.String(v);
    }
  }
}

internal static class WsTrim {
  public static string Trim(string s) => s.Trim(' ', '\t');
}
