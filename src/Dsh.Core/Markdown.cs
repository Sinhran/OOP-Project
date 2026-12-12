using System.Text;
using System.Text.RegularExpressions;

namespace Dsh;

public static class MD {
  private static readonly Regex HeadingRx = new("^(#{1,6})\\s+(.*)$", RegexOptions.ECMAScript | RegexOptions.Compiled);
  private static readonly Regex HrRx = new("^(-{3,}|\\*{3,}|_{3,})$", RegexOptions.ECMAScript | RegexOptions.Compiled);
  private static readonly Regex ListRx = new("^([-*+]|\\d+\\.)\\s+(.*)$", RegexOptions.ECMAScript | RegexOptions.Compiled);

  private static readonly string[] InlinePatterns = {
    "`([^`]+)`",
    "\\*\\*(.+?)\\*\\*",
    "~~([^~]+)~~",
    "\\*([^*\\s][^*]*)\\*",
    "\\[([^\\]]+)\\]\\(((?:[^()\\\\]|\\\\.|\\([^()]*\\))+)\\)",
  };
  private static readonly Regex[] InlineRegexes = InlinePatterns
      .Select(p => new Regex(p, RegexOptions.ECMAScript | RegexOptions.Compiled))
      .ToArray();

  public enum BlockKind { Paragraph, Blank, Heading, Code, Rule, Quote, ListItem }

  public sealed class Block {
    public BlockKind Kind { get; set; }
    public string Text { get; set; } = "";
    public int Level { get; set; }
    public int Depth { get; set; }
    public string Marker { get; set; } = "";
    public List<Span> Spans { get; set; } = new();
    public string Language { get; set; } = "";
  }

  public enum SpanKind { Plain, Code, Bold, Italic, Strike, Link }

  public sealed class Span {
    public SpanKind Kind { get; set; }
    public string Text { get; set; } = "";
    public string? Url { get; set; }
    public List<Span> Children { get; set; } = new();
  }

  public static List<Block> Parse(string md) {
    string[] lines = md.Split('\n');
    List<Block> blocks = new List<Block>();
    int i = 0;
    bool inCode = false;
    string fenceLang = "";
    StringBuilder codeBuf = new System.Text.StringBuilder();

    while (i < lines.Length) {
      string line = lines[i];
      int lead = 0;
      while (lead < line.Length && line[lead] == ' ') lead++;
      if (lead <= 3 && line.Substring(lead).StartsWith("```")) {
        if (inCode) {
          blocks.Add(new Block { Kind = BlockKind.Code, Text = codeBuf.ToString(), Language = fenceLang });
          codeBuf.Clear();
          fenceLang = "";
          inCode = false;
        } else {
          inCode = true;
          fenceLang = WsTrim.Trim(line.Substring(lead + 3)).ToLowerInvariant();
        }
        i++; continue;
      }
      if (inCode) {
        codeBuf.Append(line);
        if (i < lines.Length - 1) codeBuf.Append('\n');
        i++; continue;
      }

      string trimmed = WsTrim.Trim(line);
      if (trimmed.Length == 0) { blocks.Add(new Block { Kind = BlockKind.Blank }); i++; continue; }

      Match hm = HeadingRx.Match(trimmed);
      if (hm.Success) {
        int level = hm.Groups[1].Value.Length;
        string text = hm.Groups[2].Value;
        blocks.Add(new Block { Kind = BlockKind.Heading, Level = level, Text = text, Spans = Inline(text) });
        i++; continue;
      }
      if (HrRx.IsMatch(trimmed)) { blocks.Add(new Block { Kind = BlockKind.Rule }); i++; continue; }
      if (trimmed.StartsWith(">")) {
        string text = WsTrim.Trim(trimmed.Substring(1));
        blocks.Add(new Block { Kind = BlockKind.Quote, Text = text, Spans = Inline(text) });
        i++; continue;
      }
      int indentSpaces = 0;
      while (indentSpaces < line.Length && line[indentSpaces] == ' ') indentSpaces++;
      int depth = Math.Min(indentSpaces / 2, 4);
      Match lm = ListRx.Match(trimmed);
      if (lm.Success) {
        string markerRaw = lm.Groups[1].Value;
        string marker = markerRaw.EndsWith(".") ? markerRaw : "•";
        string rest = lm.Groups[2].Value;
        blocks.Add(new Block { Kind = BlockKind.ListItem, Depth = depth, Marker = marker, Text = rest, Spans = Inline(rest) });
        i++; continue;
      }

      blocks.Add(new Block { Kind = BlockKind.Paragraph, Text = trimmed, Spans = Inline(trimmed) });
      i++;
    }
    if (inCode)
      blocks.Add(new Block { Kind = BlockKind.Code, Text = codeBuf.ToString(), Language = fenceLang });
    return blocks;
  }

  public static List<Span> Inline(string text) {
    List<Span> result = new List<Span>();
    string rest = text;
    while (rest.Length > 0) {
      Match? best = null;
      int bestKind = -1;
      for (int idx = 0; idx < InlineRegexes.Length; idx++) {
        Match m = InlineRegexes[idx].Match(rest);
        if (m.Success && (best == null || m.Index < best.Index)) {
          best = m;
          bestKind = idx;
        }
      }
      if (best == null) { AppendPlain(result, rest); break; }
      AppendPlain(result, rest[..best.Index]);
      string inner = best.Groups.Count > 1 ? best.Groups[1].Value : "";
      switch (bestKind) {
        case 0:
          result.Add(new Span { Kind = SpanKind.Code, Text = $" {inner} " });
          break;
        case 1:
          result.Add(new Span { Kind = SpanKind.Bold, Children = Inline(inner) });
          break;
        case 2:
          result.Add(new Span { Kind = SpanKind.Strike, Children = Inline(inner) });
          break;
        case 3:
          result.Add(new Span { Kind = SpanKind.Italic, Children = Inline(inner) });
          break;
        default:
          string url = best.Groups.Count > 2 ? best.Groups[2].Value : "";
          if (Uri.TryCreate(url, UriKind.Absolute, out Uri? u) &&
              (u.Scheme == "http" || u.Scheme == "https")) {
            result.Add(new Span { Kind = SpanKind.Link, Url = url, Children = Inline(inner) });
          } else {
            AppendPlain(result, best.Value);
          }
          break;
      }
      int end = best.Index + best.Length;
      rest = end < rest.Length ? rest[end..] : "";
    }
    return result;
  }

  public static List<Span> RenderInline(string text) => Inline(text);

  private static void AppendPlain(List<Span> result, string s) {
    if (s.Length > 0) result.Add(new Span { Kind = SpanKind.Plain, Text = s });
  }

  public enum Alignment { Natural, Center, Right }

  public sealed class Table {
    public List<string> Header { get; set; } = new();
    public List<Alignment> Alignments { get; set; } = new();
    public List<List<string>> Rows { get; set; } = new();
  }

  public abstract record Segment {
    public sealed record Prose(string Text) : Segment;
    public sealed record TableSeg(Table Table, string Source) : Segment;
  }

  public static List<Segment> SplitTables(string text) {
    string[] lines = text.Split('\n');
    List<Segment> outSeg = new List<Segment>();
    List<string> prose = new List<string>();
    int i = 0;
    while (i < lines.Length) {
      string header = lines[i];
      if (i + 1 < lines.Length && header.Contains('|') &&
          DelimiterAlignments(lines[i + 1]) is { } alignments &&
          Cells(header) is { } headerCells && headerCells.Count == alignments.Count) {
        if (prose.Count > 0) { outSeg.Add(new Segment.Prose(string.Join("\n", prose))); prose.Clear(); }
        List<List<string>> rows = new List<List<string>>();
        int j = i + 2;
        while (j < lines.Length && lines[j].Contains('|') && WsTrim.Trim(lines[j]).Length > 0) {
          List<string> row = Cells(lines[j]);
          if (row.Count < headerCells.Count)
            row.AddRange(Enumerable.Repeat("", headerCells.Count - row.Count));
          rows.Add(row.Take(headerCells.Count).ToList());
          j++;
        }
        string source = string.Join("\n", lines[i..j]);
        outSeg.Add(new Segment.TableSeg(new Table { Header = headerCells, Alignments = alignments, Rows = rows }, source));
        i = j;
        continue;
      }
      prose.Add(header);
      i++;
    }
    if (prose.Count > 0) outSeg.Add(new Segment.Prose(string.Join("\n", prose)));
    return outSeg.Count == 0 ? new List<Segment> { new Segment.Prose(text) } : outSeg;
  }

  public static List<string> Cells(string line) {
    string s = WsTrim.Trim(line);
    if (s.StartsWith("|")) s = s.Substring(1);
    if (s.EndsWith("|") && !s.EndsWith("\\|")) s = s.Substring(0, s.Length - 1);
    List<string> cells = new List<string>();
    StringBuilder current = new System.Text.StringBuilder();
    bool escaped = false;
    foreach (char ch in s) {
      if (escaped) { current.Append(ch == '|' ? "|" : "\\" + ch); escaped = false; continue; }
      if (ch == '\\') { escaped = true; continue; }
      if (ch == '|') { cells.Add(current.ToString()); current.Clear(); continue; }
      current.Append(ch);
    }
    if (escaped) current.Append("\\");
    cells.Add(current.ToString());
    return cells.Select(WsTrim.Trim).ToList();
  }

  private static List<Alignment>? DelimiterAlignments(string line) {
    if (!line.Contains('-')) return null;
    List<string> parts = Cells(line);
    List<Alignment> result = new List<Alignment>();
    foreach (string p in parts) {
      if (p.Length == 0 || !p.All(c => c == '-' || c == ':') || !p.Contains('-') ||
          (p.Length >= 2 && p.Substring(1, p.Length - 2).Contains(':')))
        return null;
      result.Add((p.StartsWith(":"), p.EndsWith(":")) switch {
        (true, true) => Alignment.Center,
        (false, true) => Alignment.Right,
        _ => Alignment.Natural,
      });
    }
    return result;
  }
}
