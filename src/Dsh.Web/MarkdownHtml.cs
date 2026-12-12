using System.Text;
using Dsh;

namespace Dsh.Web;

public static class MarkdownHtml {
  public static string Render(string markdown) {
    StringBuilder sb = new StringBuilder();
    foreach (MD.Segment seg in MD.SplitTables(markdown)) {
      switch (seg) {
        case MD.Segment.TableSeg t:
          RenderTable(sb, t.Table);
          break;
        case MD.Segment.Prose p:
          RenderProse(sb, p.Text);
          break;
      }
    }
    return sb.ToString();
  }

  private static void RenderProse(StringBuilder sb, string text) {
    List<MD.Block> blocks = MD.Parse(text);
    bool inList = false;
    bool listOrdered = false;
    foreach (MD.Block b in blocks) {
      switch (b.Kind) {
        case MD.BlockKind.Blank:
          CloseList(sb, ref inList);
          break;
        case MD.BlockKind.Heading:
          CloseList(sb, ref inList);
          sb.Append($"<h{b.Level} class=\"md-h\">").Append(RenderSpans(b.Spans)).Append($"</h{b.Level}>");
          break;
        case MD.BlockKind.Rule:
          CloseList(sb, ref inList);
          sb.Append("<hr class=\"md-hr\"/>");
          break;
        case MD.BlockKind.Code:
          CloseList(sb, ref inList);
          RenderCodeBlock(sb, b.Language, b.Text);
          break;
        case MD.BlockKind.Quote:
          CloseList(sb, ref inList);
          sb.Append("<blockquote class=\"md-quote\">").Append(RenderSpans(b.Spans)).Append("</blockquote>");
          break;
        case MD.BlockKind.ListItem: {
            bool ordered = b.Marker.EndsWith('.');
            if (!inList || ordered != listOrdered) {
              CloseList(sb, ref inList);
              sb.Append(ordered ? "<ol class=\"md-list\">" : "<ul class=\"md-list\">");
              inList = true; listOrdered = ordered;
            }
            sb.Append("<li class=\"md-li\" style=\"--depth:").Append(b.Depth).Append("\">")
              .Append(RenderSpans(b.Spans)).Append("</li>");
            break;
          }
        default:
          CloseList(sb, ref inList);
          sb.Append("<p class=\"md-p\">").Append(RenderSpans(b.Spans)).Append("</p>");
          break;
      }
    }
    CloseList(sb, ref inList);
  }

  private static void CloseList(StringBuilder sb, ref bool inList) {
    if (inList) { sb.Append("</ul>"); inList = false; }
  }

  private static void RenderCodeBlock(StringBuilder sb, string lang, string code) {
    sb.Append("<div class=\"codeblock\"><div class=\"codeblock-banner\"><span class=\"codeblock-lang\">")
      .Append(HtmlEncode(string.IsNullOrEmpty(lang) ? "Code" : lang)).Append("</span>")
      .Append("<button class=\"codeblock-copy\" type=\"button\" title=\"Copy\" aria-label=\"Copy code\"></button></div>")
      .Append("<pre class=\"codeblock-body\"><code>").Append(Highlight.Code(code, lang)).Append("</code></pre></div>");
  }

  public static string RenderFenced(string? lang, string code) {
    StringBuilder sb = new StringBuilder();
    sb.Append("<div class=\"codeblock\"><div class=\"codeblock-banner\"><span class=\"codeblock-lang\">")
      .Append(HtmlEncode(string.IsNullOrWhiteSpace(lang) ? "Code" : lang)).Append("</span>")
      .Append("<button class=\"codeblock-copy\" type=\"button\" title=\"Copy\" aria-label=\"Copy code\"></button></div>")
      .Append("<pre class=\"codeblock-body\"><code>").Append(Highlight.Code(code, lang)).Append("</code></pre></div>");
    return sb.ToString();
  }

  private static void RenderTable(StringBuilder sb, MD.Table t) {
    sb.Append("<div class=\"table-wrap\"><table class=\"md-table\"><thead><tr>");
    for (int i = 0; i < t.Header.Count; i++)
      sb.Append("<th style=\"text-align:").Append(AlignCss(t.Alignments[i])).Append("\">")
        .Append(RenderInline(t.Header[i])).Append("</th>");
    sb.Append("</tr></thead><tbody>");
    foreach (List<string> row in t.Rows) {
      sb.Append("<tr>");
      for (int i = 0; i < row.Count; i++)
        sb.Append("<td style=\"text-align:").Append(AlignCss(i < t.Alignments.Count ? t.Alignments[i] : MD.Alignment.Natural))
          .Append("\">").Append(RenderInline(row[i])).Append("</td>");
      sb.Append("</tr>");
    }
    sb.Append("</tbody></table></div>");
  }

  private static string AlignCss(MD.Alignment a) => a switch {
    MD.Alignment.Center => "center",
    MD.Alignment.Right => "right",
    _ => "left",
  };

  public static string RenderInline(string text) => RenderSpans(MD.Inline(text));

  private static string RenderSpans(List<MD.Span> spans) {
    StringBuilder sb = new StringBuilder();
    foreach (MD.Span s in spans) {
      switch (s.Kind) {
        case MD.SpanKind.Plain: sb.Append(HtmlEncode(s.Text)); break;
        case MD.SpanKind.Code: sb.Append("<code class=\"md-code\">").Append(HtmlEncode(s.Text.Trim())).Append("</code>"); break;
        case MD.SpanKind.Bold: sb.Append("<strong>").Append(RenderSpans(s.Children)).Append("</strong>"); break;
        case MD.SpanKind.Italic: sb.Append("<em>").Append(RenderSpans(s.Children)).Append("</em>"); break;
        case MD.SpanKind.Strike: sb.Append("<s>").Append(RenderSpans(s.Children)).Append("</s>"); break;
        case MD.SpanKind.Link:
          string url = s.Url ?? "";
          if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            sb.Append("<a href=\"").Append(HtmlEncode(url)).Append("\" target=\"_blank\" rel=\"noopener noreferrer\">").Append(RenderSpans(s.Children)).Append("</a>");
          else
            sb.Append(RenderSpans(s.Children));
          break;
      }
    }
    return sb.ToString();
  }

  public static string HtmlEncode(string s) => System.Net.WebUtility.HtmlEncode(s);
}
