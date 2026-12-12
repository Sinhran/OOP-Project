using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;

namespace Dsh;

public static class WebText {
  public static string HtmlToText(string html) {
    string s = html.Length > 2_000_000 ? html.Substring(0, 2_000_000) : html;
    foreach (string? tag in new[] { "head", "script", "style", "noscript", "svg" }) {
      s = Regex.Replace(s, $"(?is)<{tag}[^>]*>.*?(?:</{tag}>|$)", " ");
    }
    s = Regex.Replace(s, "(?i)<br\\s*/?>", "\n");
    s = Regex.Replace(s, "(?i)</(p|div|li|h[1-6]|tr|section|article|header|footer|ul|ol|table)>", "\n\n");
    s = Regex.Replace(s, "(?i)<li[^>]*>", "- ");
    s = Regex.Replace(s, "<[^>]+>", "");
    s = DecodeEntities(s);
    s = Regex.Replace(s, "[ \\t]+", " ");
    s = Regex.Replace(s, "\n{3,}", "\n\n");
    return s.Trim();
  }

  public static string DecodeEntities(string s) {
    string outp = s;
    Regex rx = new Regex("&#(x?[0-9a-fA-F]+);");
    MatchCollection matches = rx.Matches(outp);
    if (matches.Count > 0) {
      StringBuilder result = new StringBuilder(outp.Length);
      int cursor = 0;
      foreach (Match m in matches) {
        if (m.Index > cursor) result.Append(outp, cursor, m.Index - cursor);
        string hex = m.Groups[1].Value;
        uint? val = hex.StartsWith("x", StringComparison.Ordinal)
            ? ParseUInt(hex.Substring(1), 16)
            : ParseUInt(hex, 10);
        if (val is uint v && v <= 0x10FFFF && !(v >= 0xD800 && v <= 0xDFFF))
          result.Append(v <= 0xFFFF ? ((char)v).ToString() : char.ConvertFromUtf32((int)v));
        else
          result.Append(m.Value);
        cursor = m.Index + m.Length;
      }
      if (cursor < outp.Length) result.Append(outp, cursor, outp.Length - cursor);
      outp = result.ToString();
    }
    foreach ((string? k, string? v) in new (string, string)[]
    {
      ("&lt;", "<"), ("&gt;", ">"), ("&quot;", "\""), ("&#39;", "'"), ("&apos;", "'"),
      ("&nbsp;", " "), ("&mdash;", "—"), ("&ndash;", "–"), ("&hellip;", "…"),
      ("&laquo;", "«"), ("&raquo;", "»"), ("&amp;", "&"),
    }) {
      outp = outp.Replace(k, v);
    }
    return outp;
  }

  private static uint? ParseUInt(string s, int radix) {
    if (s.Length == 0) return null;
    try {
      return radix == 16
          ? uint.Parse(s, NumberStyles.HexNumber, CultureInfo.InvariantCulture)
          : uint.Parse(s, NumberStyles.Integer, CultureInfo.InvariantCulture);
    } catch { return null; }
  }

  public static async Task<string> Search(string query, int limit, CancellationToken cancellationToken = default) {
    string url = "https://html.duckduckgo.com/html/?q=" + Uri.EscapeDataString(query);
    Tools.WebResponse response = await Tools.FetchPinned(new Uri(url, UriKind.Absolute), 2_000_000, cancellationToken)
        .ConfigureAwait(false);
    if (response.Status is < 200 or >= 300)
      throw ToolError.Failed($"search failed: HTTP {response.Status}");
    return ParseResults(response.Body, limit);
  }

  public static string ParseResults(string html, int limit) {
    List<string> results = new List<string>();
    Regex linkRx = new Regex("<a[^>]+class=\"result__a\"[^>]+href=\"([^\"]+)\"[^>]*>(.*?)</a>");
    Regex snipRx = new Regex("class=\"result__snippet\"[^>]*>(.*?)</a>");
    MatchCollection links = linkRx.Matches(html);
    MatchCollection snips = snipRx.Matches(html);
    for (int i = 0; i < links.Count; i++) {
      if (results.Count >= limit) break;
      Match m = links[i];
      string href = m.Groups[1].Value;
      int uddg = href.IndexOf("uddg=", StringComparison.Ordinal);
      if (uddg >= 0) {
        string u = href.Substring(uddg + "uddg=".Length);
        int amp = u.IndexOf('&');
        if (amp >= 0) u = u.Substring(0, amp);
        string? decoded = null;
        try { decoded = Uri.UnescapeDataString(u); } catch { decoded = null; }
        href = decoded ?? href;
      }
      string title = DecodeEntities(Regex.Replace(m.Groups[2].Value, "<[^>]+>", ""));
      string snip = "";
      int nextLinkLoc = i + 1 < links.Count ? links[i + 1].Index : html.Length;
      Match? sm = snips.Cast<Match>().FirstOrDefault(x => x.Index > m.Index && x.Index < nextLinkLoc);
      if (sm != null) {
        snip = DecodeEntities(Regex.Replace(sm.Groups[1].Value, "<[^>]+>", "")).TrimWhitespaceOnly();
      }
      results.Add($"{results.Count + 1}. {title}\n   {href}\n   {snip}");
    }
    return results.Count == 0 ? "no results" : string.Join("\n\n", results);
  }

  private static string TrimWhitespaceOnly(this string s) {
    int start = 0;
    int end = s.Length;
    while (start < end && char.IsWhiteSpace(s[start]) && s[start] != '\n' && s[start] != '\r') start++;
    while (end > start && char.IsWhiteSpace(s[end - 1]) && s[end - 1] != '\n' && s[end - 1] != '\r') end--;
    return s.Substring(start, end - start);
  }
}
