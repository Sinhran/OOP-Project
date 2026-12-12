using System.Text;
using System.Text.RegularExpressions;

namespace Dsh.Web;

public static partial class Highlight {
  private enum LangKind { Plain, CStyle, Swift, Python, Rust, Shell, Json, Sql, Html, Markup }

  private static readonly Dictionary<string, LangKind> Kinds = new(StringComparer.OrdinalIgnoreCase) {
    ["c"] = LangKind.CStyle,
    ["h"] = LangKind.CStyle,
    ["cpp"] = LangKind.CStyle,
    ["cc"] = LangKind.CStyle,
    ["cxx"] = LangKind.CStyle,
    ["hpp"] = LangKind.CStyle,
    ["cs"] = LangKind.CStyle,
    ["csharp"] = LangKind.CStyle,
    ["java"] = LangKind.CStyle,
    ["js"] = LangKind.CStyle,
    ["javascript"] = LangKind.CStyle,
    ["jsx"] = LangKind.CStyle,
    ["mjs"] = LangKind.CStyle,
    ["ts"] = LangKind.CStyle,
    ["typescript"] = LangKind.CStyle,
    ["tsx"] = LangKind.CStyle,
    ["go"] = LangKind.CStyle,
    ["kotlin"] = LangKind.CStyle,
    ["scala"] = LangKind.CStyle,
    ["php"] = LangKind.CStyle,
    ["swift"] = LangKind.Swift,
    ["py"] = LangKind.Python,
    ["python"] = LangKind.Python,
    ["rs"] = LangKind.Rust,
    ["rust"] = LangKind.Rust,
    ["sh"] = LangKind.Shell,
    ["bash"] = LangKind.Shell,
    ["zsh"] = LangKind.Shell,
    ["shell"] = LangKind.Shell,
    ["console"] = LangKind.Shell,
    ["shell-session"] = LangKind.Shell,
    ["json"] = LangKind.Json,
    ["jsonc"] = LangKind.Json,
    ["sql"] = LangKind.Sql,
    ["html"] = LangKind.Html,
    ["xml"] = LangKind.Html,
    ["svg"] = LangKind.Html,
    ["css"] = LangKind.Markup,
    ["scss"] = LangKind.Markup,
    ["diff"] = LangKind.Plain,
    ["patch"] = LangKind.Plain,
    ["text"] = LangKind.Plain,
    ["txt"] = LangKind.Plain,
  };

  private static readonly HashSet<string> CStyleKw = new(StringComparer.Ordinal) {
    "abstract", "as", "async", "await", "base", "bool", "break", "byte", "case", "catch", "char",
    "class", "const", "continue", "decimal", "default", "delegate", "do", "double", "dynamic",
    "else", "enum", "event", "explicit", "export", "extends", "extern", "false", "finally",
    "final", "float", "for", "foreach", "from", "func", "function", "get", "go", "goto", "if",
    "implements", "implicit", "import", "in", "instanceof", "int", "interface", "internal", "is",
    "lambda", "let", "lock", "long", "namespace", "native", "new", "nil", "not", "null",
    "object", "operator", "out", "override", "package", "params", "private", "protected",
    "public", "raise", "readonly", "record", "ref", "return", "sealed", "select", "set",
    "short", "sizeof", "stackalloc", "static", "string", "struct", "super", "switch", "this",
    "throw", "throws", "true", "try", "type", "typeof", "uint", "ulong", "unchecked", "unsafe",
    "ushort", "using", "var", "virtual", "void", "volatile", "when", "where", "while", "with",
    "yield", "def", "elif", "and", "or", "async", "constructor", "declare", "keyof", "never",
    "unknown", "any", "enum", "instanceof", "void",
  };

  private static readonly HashSet<string> SwiftKw = new(StringComparer.Ordinal) {
    "actor", "associatedtype", "async", "await", "break", "case", "catch", "class", "continue",
    "convenience", "defer", "deinit", "do", "else", "enum", "extension", "fallthrough", "false",
    "fileprivate", "final", "for", "func", "get", "guard", "if", "import", "in", "indirect",
    "init", "inout", "internal", "is", "lazy", "let", "mutating", "nil", "nonisolated", "open",
    "operator", "override", "private", "protocol", "public", "repeat", "required", "rethrows",
    "return", "self", "Self", "set", "some", "static", "struct", "subscript", "super", "switch",
    "throw", "throws", "true", "try", "typealias", "var", "where", "while", "weak", "unowned",
    "willSet", "didSet", "any", "as", "default", "is",
  };

  private static readonly HashSet<string> PyKw = new(StringComparer.Ordinal) {
    "and", "as", "assert", "async", "await", "break", "class", "continue", "def", "del",
    "elif", "else", "except", "False", "finally", "for", "from", "global", "if", "import",
    "in", "is", "lambda", "None", "nonlocal", "not", "or", "pass", "raise", "return", "True",
    "try", "while", "with", "yield", "self",
  };

  private static readonly HashSet<string> RustKw = new(StringComparer.Ordinal) {
    "as", "async", "await", "break", "const", "continue", "crate", "dyn", "else", "enum",
    "extern", "false", "fn", "for", "if", "impl", "in", "let", "loop", "match", "mod", "move",
    "mut", "pub", "ref", "return", "self", "Self", "static", "struct", "super", "trait", "true",
    "type", "unsafe", "use", "where", "while", "Some", "None", "Ok", "Err",
  };

  private static readonly HashSet<string> ShellKw = new(StringComparer.Ordinal) {
    "if", "then", "else", "elif", "fi", "for", "while", "do", "done", "case", "esac", "in",
    "function", "return", "local", "export", "source", "set", "unset", "echo", "cd", "exit",
    "eval", "exec", "test", "shift", "read", "true", "false",
  };

  private static readonly HashSet<string> SqlKw = new(StringComparer.OrdinalIgnoreCase) {
    "select", "from", "where", "insert", "into", "values", "update", "set", "delete", "create",
    "table", "drop", "alter", "add", "column", "index", "join", "inner", "left", "right",
    "outer", "on", "group", "by", "order", "having", "limit", "offset", "as", "and", "or",
    "not", "null", "is", "in", "like", "between", "primary", "key", "foreign", "references",
    "distinct", "union", "all", "case", "when", "then", "else", "end", "with", "asc", "desc",
  };

  private static readonly HashSet<string> MarkupKw = new(StringComparer.Ordinal) {
    "important", "inherit", "initial", "unset", "none", "auto", "flex", "grid", "block",
    "inline", "absolute", "relative", "fixed", "sticky", "hidden", "solid", "transparent",
  };

  public static string Code(string code, string? lang) {
    LangKind kind = lang is not null && Kinds.TryGetValue(lang.Trim(), out LangKind k) ? k : LangKind.Plain;
    if (kind == LangKind.Plain) return WebEncode(code);
    if (kind == LangKind.Html) return Html(code);
    if (kind == LangKind.Markup) return Css(code);
    if (kind == LangKind.Json) return Json(code);
    return General(code, kind);
  }

  private static HashSet<string> KeywordsFor(LangKind k) => k switch {
    LangKind.Swift => SwiftKw,
    LangKind.Python => PyKw,
    LangKind.Rust => RustKw,
    LangKind.Shell => ShellKw,
    LangKind.Sql => SqlKw,
    _ => CStyleKw,
  };

  private static string General(string code, LangKind kind) {
    HashSet<string> kws = KeywordsFor(kind);
    StringBuilder sb = new StringBuilder(code.Length + 64);
    int i = 0;
    bool atLineStart = true;

    while (i < code.Length) {
      char c = code[i];

      if (c == '\n') { sb.Append('\n'); i++; atLineStart = true; continue; }
      if (char.IsWhiteSpace(c)) { sb.Append(c); i++; continue; }

      if (c == '#') {
        if (kind is LangKind.Python or LangKind.Shell or LangKind.Rust or LangKind.CStyle && code.AsSpan(i).StartsWith("#!/")) {
          int end = code.IndexOf('\n', i);
          if (end < 0) end = code.Length;
          Span(sb, "com", code[i..end]); i = end; atLineStart = false; continue;
        }
        if (kind is LangKind.Python or LangKind.Shell or LangKind.Rust) {
          int end = code.IndexOf('\n', i);
          if (end < 0) end = code.Length;
          Span(sb, "com", code[i..end]); i = end; atLineStart = false; continue;
        }
      }
      if (c == '/' && i + 1 < code.Length && code[i + 1] == '/') {
        int end = code.IndexOf('\n', i);
        if (end < 0) end = code.Length;
        Span(sb, "com", code[i..end]); i = end; atLineStart = false; continue;
      }
      if (c == '-' && i + 1 < code.Length && code[i + 1] == '-' && kind == LangKind.Sql) {
        int end = code.IndexOf('\n', i);
        if (end < 0) end = code.Length;
        Span(sb, "com", code[i..end]); i = end; atLineStart = false; continue;
      }
      if (c == '/' && i + 1 < code.Length && code[i + 1] == '*') {
        int end = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
        end = end < 0 ? code.Length : end + 2;
        Span(sb, "com", code[i..end]); i = end; atLineStart = false; continue;
      }

      if (kind == LangKind.Python && (code.AsSpan(i).StartsWith("\"\"\"") || code.AsSpan(i).StartsWith("'''"))) {
        string q = code.Substring(i, 3);
        int end = code.IndexOf(q, i + 3, StringComparison.Ordinal);
        end = end < 0 ? code.Length : end + 3;
        Span(sb, "str", code[i..end]); i = end; atLineStart = false; continue;
      }

      if (c is '"' or '\'' or '`') {
        char quote = c;
        int j = i + 1;
        while (j < code.Length) {
          if (code[j] == '\\' && j + 1 < code.Length) { j += 2; continue; }
          if (code[j] == quote) { j++; break; }
          if (code[j] == '\n' && quote != '`') break;
          j++;
        }
        Span(sb, "str", code[i..Math.Min(j, code.Length)]);
        i = Math.Min(j, code.Length); atLineStart = false; continue;
      }

      if (char.IsDigit(c) || (atLineStart && c == '.' && i + 1 < code.Length && char.IsDigit(code[i + 1]))) {
        int j = i;
        while (j < code.Length && (char.IsLetterOrDigit(code[j]) || code[j] == '.' || code[j] == '_')) {
          if (code[j] == '.' && j + 1 < code.Length && !char.IsDigit(code[j + 1])) break;
          j++;
        }
        Span(sb, "num", code[i..j]); i = j; atLineStart = false; continue;
      }

      if (char.IsLetter(c) || c == '_') {
        int j = i;
        while (j < code.Length && (char.IsLetterOrDigit(code[j]) || code[j] == '_')) j++;
        string word = code[i..j];
        int next = j;
        while (next < code.Length && (code[next] == ' ' || code[next] == '\t')) next++;
        bool isCall = next < code.Length && code[next] == '(';
        if (kws.Contains(word)) Span(sb, "kw", word);
        else if (char.IsUpper(word[0]) && kind is not LangKind.Shell) Span(sb, "type", word);
        else if (isCall) Span(sb, "fn", word);
        else sb.Append(WebEncode(word));
        i = j; atLineStart = false; continue;
      }

      sb.Append(WebEncode(c.ToString()));
      i++; atLineStart = false;
    }
    return sb.ToString();
  }

  private static string Html(string code) {
    StringBuilder sb = new StringBuilder(code.Length + 64);
    int i = 0;
    while (i < code.Length) {
      if (code.AsSpan(i).StartsWith("<!--")) {
        int end = code.IndexOf("-->", i + 4, StringComparison.Ordinal);
        end = end < 0 ? code.Length : end + 3;
        Span(sb, "com", code[i..end]); i = end; continue;
      }
      char c = code[i];
      if (c == '<') {
        int j = i + 1;
        if (j < code.Length && code[j] == '/') j++;
        int nameStart = j;
        while (j < code.Length && (char.IsLetterOrDigit(code[j]) || code[j] is '-' or '_' or ':')) j++;
        sb.Append(WebEncode("<" + (nameStart > i + 1 ? "/" : "")));
        Span(sb, "tag", code[nameStart..j]);
        while (j < code.Length && code[j] != '>') {
          if (code[j] == '"' || code[j] == '\'') {
            char q = code[j];
            int k = j + 1;
            while (k < code.Length && code[k] != q) k++;
            k = Math.Min(k + 1, code.Length);
            Span(sb, "str", code[j..k]); j = k; continue;
          }
          if (char.IsLetter(code[j])) {
            int k = j;
            while (k < code.Length && (char.IsLetterOrDigit(code[k]) || code[k] is '-' or '_' or ':')) k++;
            Span(sb, "attr", code[j..k]); j = k; continue;
          }
          sb.Append(WebEncode(code[j].ToString()));
          j++;
        }
        if (j < code.Length) { sb.Append(WebEncode(">")); j++; }
        i = j; continue;
      }
      sb.Append(WebEncode(c.ToString()));
      i++;
    }
    return sb.ToString();
  }

  private static string Css(string code) {
    StringBuilder sb = new StringBuilder(code.Length + 64);
    int i = 0;
    while (i < code.Length) {
      if (code.AsSpan(i).StartsWith("/*")) {
        int end = code.IndexOf("*/", i + 2, StringComparison.Ordinal);
        end = end < 0 ? code.Length : end + 2;
        Span(sb, "com", code[i..end]); i = end; continue;
      }
      char c = code[i];
      if (c == '"' || c == '\'') {
        char q = c; int j = i + 1;
        while (j < code.Length && code[j] != q) j++;
        j = Math.Min(j + 1, code.Length);
        Span(sb, "str", code[i..j]); i = j; continue;
      }
      if (c == '@' && i + 1 < code.Length && char.IsLetter(code[i + 1])) {
        int j = i + 1;
        while (j < code.Length && (char.IsLetterOrDigit(code[j]) || code[j] == '-')) j++;
        Span(sb, "kw", code[i..j]); i = j; continue;
      }
      bool isPropName = i == 0 || code[i - 1] is '{' or ';' or '\n';
      if (isPropName) {
        int j = i;
        while (j < code.Length && (char.IsLetterOrDigit(code[j]) || code[j] == '-')) j++;
        if (j > i && j < code.Length && code[j] == ':') {
          Span(sb, "attr", code[i..j]); i = j; continue;
        }
      }
      if (c == '#') {
        int j = i + 1;
        while (j < code.Length && char.IsLetterOrDigit(code[j])) j++;
        Span(sb, "num", code[i..j]); i = j; continue;
      }
      sb.Append(WebEncode(c.ToString()));
      i++;
    }
    return sb.ToString();
  }

  private static string Json(string code) {
    StringBuilder sb = new StringBuilder(code.Length + 64);
    int i = 0;
    while (i < code.Length) {
      char c = code[i];
      if (c == '"') {
        int j = i + 1;
        while (j < code.Length) {
          if (code[j] == '\\' && j + 1 < code.Length) { j += 2; continue; }
          if (code[j] == '"') { j++; break; }
          j++;
        }
        int k = j;
        while (k < code.Length && (code[k] == ' ' || code[k] == '\t')) k++;
        bool isKey = k < code.Length && code[k] == ':';
        Span(sb, isKey ? "prop" : "str", code[i..Math.Min(j, code.Length)]);
        i = Math.Min(j, code.Length); continue;
      }
      if (char.IsDigit(c) || c == '-') {
        int j = i + 1;
        while (j < code.Length && (char.IsDigit(code[j]) || code[j] is '.' or 'e' or 'E' or '+' or '-')) j++;
        Span(sb, "num", code[i..j]); i = j; continue;
      }
      if (char.IsLetter(c)) {
        int j = i;
        while (j < code.Length && char.IsLetter(code[j])) j++;
        string w = code[i..j];
        if (w is "true" or "false" or "null") Span(sb, "kw", w); else sb.Append(WebEncode(w));
        i = j; continue;
      }
      sb.Append(WebEncode(c.ToString()));
      i++;
    }
    return sb.ToString();
  }

  private static void Span(StringBuilder sb, string cls, string text) {
    if (text.Length == 0) return;
    sb.Append("<span class=\"tok-").Append(cls).Append("\">").Append(WebEncode(text)).Append("</span>");
  }

  private static string WebEncode(string s) => System.Net.WebUtility.HtmlEncode(s);
}
