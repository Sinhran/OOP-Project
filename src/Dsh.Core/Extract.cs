using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;

namespace Dsh;

public sealed class CancelFlag {
  private readonly object _lock = new();
  private bool _flag = false;
  public void Cancel() { lock (_lock) _flag = true; }
  public bool IsCancelled { get { lock (_lock) return _flag; } }
}

public static class Extract {
  public static Attachment AttachmentInfo(string path) {
    string ext = ExtOf(path);
    return new Attachment { Path = path, Name = Path.GetFileName(path), Kind = Kind(ext) };
  }

  public static Attachment Attachment(string path, CancelFlag? cancel = null) {
    string ext = ExtOf(path);
    Attachment a = AttachmentInfo(path);
    a.ExtractedText = ExtractText(path, ext, cancel);
    return a;
  }

  public static async Task<List<Attachment>> Attachments(IReadOnlyList<string> paths, CancellationToken cancellationToken = default) {
    CancelFlag cancel = new CancelFlag();
    using CancellationTokenRegistration reg = cancellationToken.Register(() => cancel.Cancel());
    AmbientToken.Value = cancellationToken;
    try {
      return await Task.Run(() => paths.Select(p =>
          cancel.IsCancelled ? AttachmentInfo(p) : Attachment(p, cancel)).ToList());
    } finally { AmbientToken.Value = default; }
  }

  private static readonly AsyncLocal<CancellationToken> AmbientToken = new();

  private static string ExtOf(string path) {
    string ext = Path.GetExtension(path);
    return (ext.Length > 0 ? ext.Substring(1) : "").ToLowerInvariant();
  }

  private static string Kind(string ext) => ext switch {
    "png" or "jpg" or "jpeg" or "gif" or "webp" or "heic" => "image",
    "pdf" => "pdf",
    "doc" or "docx" or "rtf" or "rtfd" or "odt" => "doc",
    "xls" or "xlsx" or "csv" or "tsv" or "ods" => "sheet",
    "ppt" or "pptx" or "key" => "slides",
    _ => "text",
  };

  private static bool Cancelled(CancelFlag? flag) => flag?.IsCancelled ?? AmbientToken.Value.IsCancellationRequested;

  private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

  private static string? DecodeUtf8(byte[] data) {
    try { return StrictUtf8.GetString(data); } catch { return null; }
  }

  private static string? ReadUtf8File(string path) {
    try { return StrictUtf8.GetString(File.ReadAllBytes(path)); } catch { return null; }
  }

  private static long FileSize(string path) {
    try { return new FileInfo(path).Length; } catch { return 0; }
  }

  private static bool IsRunning(Process p) {
    try { return !p.HasExited; } catch { return false; }
  }

  private static string ExtractText(string path, string ext, CancelFlag? cancel = null) {
    switch (ext) {
      case "pdf": {
          if (FileSize(path) > 20_000_000) return "(file too large)";
          try {
            using PdfDocument doc = UglyToad.PdfPig.PdfDocument.Open(path);
            StringBuilder outp = new StringBuilder();
            int pages = Math.Min(doc.NumberOfPages, 100);
            for (int i = 1; i <= pages; i++)
              outp.Append(doc.GetPage(i).Text).Append('\n');
            return Graphemes.Prefix(outp.ToString(), 200_000);
          } catch { return "(could not read PDF)"; }
        }

      case "doc" or "docx" or "rtf" or "rtfd" or "odt": {
          string tmp = Path.GetTempPath() + $"dsh-{Guid.NewGuid().ToString("D").ToUpperInvariant()}.txt";
          Process? p = null;
          try {
            ProcessStartInfo psi = new ProcessStartInfo {
              FileName = "/usr/bin/textutil",
              UseShellExecute = false,
              RedirectStandardOutput = true,
              RedirectStandardError = true,
            };
            psi.ArgumentList.Add("-convert");
            psi.ArgumentList.Add("txt");
            psi.ArgumentList.Add("-output");
            psi.ArgumentList.Add(tmp);
            psi.ArgumentList.Add(path);
            p = Process.Start(psi);
          } catch { }
          string result;
          if (p != null) {
            DateTime deadline = DateTime.UtcNow.AddSeconds(20);
            while (IsRunning(p) && DateTime.UtcNow < deadline && !Cancelled(cancel)) Thread.Sleep(TimeSpan.FromSeconds(0.05));
            if (IsRunning(p)) Shell.KillTree(p);
            try { p.WaitForExit(); } catch { }
          }
          if (Cancelled(cancel)) result = "(extraction cancelled)";
          else if (FileSize(tmp) > 2_000_000) result = "(file too large)";
          else if (ReadUtf8File(tmp) is not { } text || text.Length == 0) result = "(could not convert document)";
          else result = Graphemes.Prefix(text, 200_000);
          try { File.Delete(tmp); } catch { }
          return result;
        }

      case "xlsx" or "pptx" or "key":
        return UnzipXml(path, ext, cancel);

      case "csv" or "tsv": {
          if (FileSize(path) > 20_000_000) return "(file too large)";
          return Graphemes.Prefix(ReadUtf8File(path) ?? "", 200_000);
        }

      case "png" or "jpg" or "jpeg" or "gif" or "webp" or "heic": {
          if (ImageSize(path) is { } size)
            return $"(image {Path.GetFileName(path)}, {size.Width}x{size.Height})";
          return "(could not read image)";
        }

      default: {
          long size;
          try { size = new FileInfo(path).Length; } catch { return "(could not read file)"; }
          if (size > 2_000_000) return $"(file too large: {size} bytes)";
          byte[] data;
          try { data = File.ReadAllBytes(path); } catch { return "(could not read file)"; }
          if (DecodeUtf8(data) is { } s) return Graphemes.Prefix(s, 200_000);
          return "(binary file)";
        }
    }
  }

  private static string UnzipXml(string path, string ext, CancelFlag? cancel = null) {
    if (FileSize(path) > 20_000_000) return "(file too large)";
    List<string> members = ZipMembers(path, cancel);
    if (members.Count == 0) return "(could not list archive contents)";
    List<string> wanted;
    switch (ext) {
      case "xlsx":
        wanted = members.Where(m => m.StartsWith("xl/worksheets/", StringComparison.Ordinal) && m.EndsWith(".xml", StringComparison.Ordinal))
                        .OrderBy(SheetOrder).ToList();
        break;
      case "pptx":
        wanted = members.Where(m => m.StartsWith("ppt/slides/slide", StringComparison.Ordinal) && m.EndsWith(".xml", StringComparison.Ordinal))
                        .OrderBy(SlideOrder).ToList();
        break;
      case "key":
        return "(Keynote: export as PDF for text extraction)";
      default:
        wanted = members.Where(m => m == "word/document.xml").ToList();
        break;
    }
    List<string> sharedStrings = new List<string>();
    if (ext == "xlsx" && members.FirstOrDefault(m => m == "xl/sharedStrings.xml") is { } member
        && UnzipData(path, member, cap: 2_000_000, cancel) is { } ssData) {
      sharedStrings = XLSXText.SharedStrings(ssData);
    }
    StringBuilder outp = new StringBuilder();
    bool sawContent = false;
    foreach (string m in wanted) {
      byte[]? data = UnzipData(path, m, cap: 2_000_000, cancel);
      if (data == null || data.Length == 0) continue;
      string text;
      if (ext == "xlsx") {
        text = XLSXText.Worksheet(data, sharedStrings);
      } else {
        string? xml = DecodeUtf8(data);
        if (xml == null) continue;
        string stripped = Regex.Replace(xml, "<[^>]+>", " ");
        text = Regex.Replace(WebText.DecodeEntities(stripped), @"\s+", " ");
      }
      if (text.Trim().Length != 0) sawContent = true;
      outp.Append(text).Append('\n');
      if (Graphemes.Count(outp.ToString()) > 200_000) break;
    }
    if (outp.Length == 0) return "(no extractable content)";
    return Graphemes.Prefix(outp.ToString(), 200_000) + (sawContent ? "" : "\n(no readable text found)");
  }

  private static List<string> ZipMembers(string path, CancelFlag? cancel = null) {
    byte[]? data = RunUnzip(path, new[] { "-Z1", path }, cap: 2_000_000, cancel);
    if (data == null || data.Length >= 2_000_000) return new List<string>();
    string? s = DecodeUtf8(data);
    if (s == null) return new List<string>();
    return s.Split('\n').Where(l => l.Length != 0 && !l.StartsWith("-", StringComparison.Ordinal)).ToList();
  }

  private static byte[]? UnzipData(string path, string member, int cap, CancelFlag? cancel = null)
      => RunUnzip(path, new[] { "-p", path, member }, cap, cancel);

  private static byte[]? RunUnzip(string path, string[] arguments, int cap, CancelFlag? cancel = null) {
    ProcessStartInfo psi = new ProcessStartInfo {
      FileName = "/usr/bin/unzip",
      UseShellExecute = false,
      RedirectStandardOutput = true,
      RedirectStandardError = true,
    };
    foreach (string a in arguments) psi.ArgumentList.Add(a);
    Process? process;
    try { process = Process.Start(psi); } catch { return null; }
    if (process == null) return null;
    Shell.OutputBuffer output = new Shell.OutputBuffer(cap);
    Shell.OutputBuffer errBox = new Shell.OutputBuffer(65_536);
    CountdownEvent drains = new CountdownEvent(1);
    Shell.Drain(process.StandardOutput.BaseStream, output, drains);
    Shell.Drain(process.StandardError.BaseStream, errBox, drains);
    drains.Signal();
    DateTime deadline = DateTime.UtcNow.AddSeconds(20);
    while (IsRunning(process) && DateTime.UtcNow < deadline && !Cancelled(cancel)) Thread.Sleep(TimeSpan.FromSeconds(0.02));
    if (IsRunning(process)) Shell.KillTree(process);
    process.WaitForExit();
    drains.Wait(TimeSpan.FromSeconds(3));
    if (Cancelled(cancel) || process.ExitCode != 0) return null;
    byte[] data = output.Data();
    return data.Length < cap ? data : null;
  }

  private static long SlideOrder(string member) => Digits(member);
  private static long SheetOrder(string member) => Digits(member);

  private static long Digits(string member) {
    string d = Regex.Replace(member, @"\D", "");
    return long.TryParse(d, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out long l) ? l : 0;
  }

  private static (int Width, int Height)? ImageSize(string path) {
    byte[] data;
    try { data = File.ReadAllBytes(path); } catch { return null; }
    try {
      if (data.Length >= 24 && data[0] == 0x89 && data[1] == 0x50 && data[2] == 0x4E && data[3] == 0x47
          && data[4] == 0x0D && data[5] == 0x0A && data[6] == 0x1A && data[7] == 0x0A)
        return (Be32(data, 16), Be32(data, 20));
      if (data.Length >= 10 && data[0] == (byte)'G' && data[1] == (byte)'I' && data[2] == (byte)'F')
        return (Le16(data, 6), Le16(data, 8));
      if (data.Length >= 4 && data[0] == 0xFF && data[1] == 0xD8)
        return JpegSize(data);
      if (data.Length >= 30 && data[0] == (byte)'R' && data[1] == (byte)'I' && data[2] == (byte)'F'
          && data[3] == (byte)'F' && data[8] == (byte)'W' && data[9] == (byte)'E' && data[10] == (byte)'B'
          && data[11] == (byte)'P')
        return WebpSize(data);
      return HeicSize(data);
    } catch { return null; }
  }

  private static int Be32(byte[] d, int o) => (d[o] << 24) | (d[o + 1] << 16) | (d[o + 2] << 8) | d[o + 3];
  private static int Le16(byte[] d, int o) => d[o] | (d[o + 1] << 8);

  private static (int, int)? JpegSize(byte[] d) {
    int pos = 2;
    while (pos + 9 < d.Length) {
      if (d[pos] != 0xFF) { pos++; continue; }
      byte marker = d[pos + 1];
      if ((marker >= 0xC0 && marker <= 0xCF && marker is not 0xC4 and not 0xC8 and not 0xCC))
        return (Be16(d, pos + 7), Be16(d, pos + 5));
      int len = Be16(d, pos + 2);
      if (len < 2) return null;
      pos += 2 + len;
    }
    return null;
  }

  private static int Be16(byte[] d, int o) => (d[o] << 8) | d[o + 1];

  private static (int, int)? WebpSize(byte[] d) {
    string fourcc = Encoding.ASCII.GetString(d, 12, 4);
    switch (fourcc) {
      case "VP8X":
        if (d.Length < 30) return null;
        return (1 + (d[24] | (d[25] << 8) | (d[26] << 16)), 1 + (d[27] | (d[28] << 8) | (d[29] << 16)));
      case "VP8L":
        if (d.Length < 25 || d[20] != 0x2F) return null;
        int bits = d[21] | (d[22] << 8) | (d[23] << 16) | (d[24] << 24);
        return (1 + (bits & 0x3FFF), 1 + ((bits >> 14) & 0x3FFF));
      case "VP8 ":
        if (d.Length < 30 || d[23] != 0x9D || d[24] != 0x01 || d[25] != 0x2A) return null;
        return (Le16(d, 26) & 0x3FFF, Le16(d, 28) & 0x3FFF);
      default:
        return null;
    }
  }

  private static (int, int)? HeicSize(byte[] d) {
    for (int i = 0; i + 16 <= d.Length; i++) {
      if (d[i] == (byte)'i' && d[i + 1] == (byte)'s' && d[i + 2] == (byte)'p' && d[i + 3] == (byte)'e')
        return (Be32(d, i + 8), Be32(d, i + 12));
    }
    return null;
  }
}

public static class XLSXText {
  public static List<string> SharedStrings(byte[] data) {
    string? xml = DecodeUtf8(data);
    if (xml == null) return new List<string>();
    return Captures(@"<si\b[^>]*>(.*?)</si>", xml).Select(match => {
      string item = match.Count > 0 ? match[match.Count - 1] : "";
      return WebText.DecodeEntities(string.Join("", Captures(@"<t\b[^>]*>(.*?)</t>", item).Select(m => m[m.Count - 1])));
    }).ToList();
  }

  public static string Worksheet(byte[] data, List<string> sharedStrings) {
    string? xml = DecodeUtf8(data);
    if (xml == null) return "";
    return string.Join("\n", Captures(@"<row\b[^>]*>(.*?)</row>", xml).Select(match => {
      string row = match.Count > 0 ? match[match.Count - 1] : "";
      return string.Join("\t", Captures(@"<c\b([^>]*?)(?:/>|>(.*?)</c>)", row).Select(cell => {
        string attributes = cell.Count > 1 ? cell[1] : "";
        string body = cell.Count > 2 ? cell[2] : "";
        string type = Captures(@"\bt\s*=\s*[""']([^""']+)[""']", attributes).FirstOrDefault() is { } tm
            ? tm[tm.Count - 1] : "";
        string? vCap = Captures(@"<v\b[^>]*>(.*?)</v>", body).FirstOrDefault() is { } vm ? vm[vm.Count - 1] : null;
        string value;
        if (type == "s" && vCap != null
            && int.TryParse(vCap, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out int index)
            && index >= 0 && index < sharedStrings.Count) {
          value = sharedStrings[index];
        } else if (type == "inlineStr") {
          value = WebText.DecodeEntities(string.Join("", Captures(@"<t\b[^>]*>(.*?)</t>", body).Select(m => m[m.Count - 1])));
        } else {
          value = WebText.DecodeEntities(vCap ?? "");
        }
        return value;
      }));
    }));
  }

  private static List<List<string>> Captures(string pattern, string text) {
    Regex rx;
    try { rx = new Regex(pattern, RegexOptions.Singleline); } catch (ArgumentException) { return new List<List<string>>(); }
    List<List<string>> result = new List<List<string>>();
    foreach (Match m in rx.Matches(text)) {
      List<string> groups = new List<string>(m.Groups.Count);
      for (int i = 0; i < m.Groups.Count; i++) {
        Group g = m.Groups[i];
        groups.Add(!g.Success ? "" : g.Value);
      }
      result.Add(groups);
    }
    return result;
  }

  private static readonly Encoding StrictUtf8 = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

  private static string? DecodeUtf8(byte[] data) {
    try { return StrictUtf8.GetString(data); } catch { return null; }
  }
}
