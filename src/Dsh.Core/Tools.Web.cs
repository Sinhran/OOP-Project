using System.Globalization;
using System.Net;
using System.Text;

namespace Dsh;

public static partial class Tools {
  public sealed record WebResponse(int Status, Uri Url, Dictionary<string, string> Headers, string Body);

  private static bool HeaderSeparator(string s, int start, out int sepStart, out int sepLen) {
    int crlf = s.IndexOf("\r\n\r\n", start, StringComparison.Ordinal);
    int lf = s.IndexOf("\n\n", start, StringComparison.Ordinal);
    if (crlf >= 0 && (lf < 0 || crlf < lf)) { sepStart = crlf; sepLen = 4; return true; }
    if (lf >= 0) { sepStart = lf; sepLen = 2; return true; }
    sepStart = 0; sepLen = 0; return false;
  }

  private static bool LooksLikeStatusLine(string s) {
    if (!s.StartsWith("HTTP/", StringComparison.Ordinal)) return false;
    int nl = s.IndexOfAny('\r', '\n');
    string line = nl < 0 ? s : s.Substring(0, nl);
    string[] parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    return parts.Length >= 2 && parts[0].Length > 5 &&
           parts[1].Length == 3 && parts[1].All(ch => ch >= '0' && ch <= '9');
  }

  private static bool IsInterimBlock(string block) {
    string[] lines = block.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
    if (lines.Length == 0) return false;
    string statusLine = lines[0];
    if (!LooksLikeStatusLine(statusLine)) return false;
    string[] parts = statusLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
    if (parts.Length < 2) return false;
    string code = parts[1];
    if (code.Length != 3 || !int.TryParse(code, NumberStyles.Integer, CultureInfo.InvariantCulture, out int codeVal)
        || codeVal is < 100 or >= 200) return false;
    return lines.Skip(1).All(l => l.Contains(':'));
  }

  public static async Task<WebResponse> FetchPinned(Uri initial, int cap, CancellationToken cancellationToken = default) {
    Uri url = initial;
    HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
    for (int hop = 0; hop <= 5; hop++) {
      if (!visited.Add(url.AbsoluteUri)) throw ToolError.Failed("redirect loop");
      (string? host, List<string>? addresses) = await PublicAddresses(url, cancellationToken).ConfigureAwait(false);
      if (addresses.Count == 0) throw ToolError.Failed($"cannot resolve host {host}");
      int port = url.IsDefaultPort ? (url.Scheme == "https" ? 443 : 80) : url.Port;
      List<string> resolves = new List<string>();
      foreach (string address in addresses) {
        string pinned = address.Contains(':') ? $"[{address}]" : address;
        resolves.Add("--resolve");
        resolves.Add($"{host}:{port}:{pinned}");
      }
      List<string> args = new List<string> {
        "--disable", "--silent", "--show-error", "--http1.1", "--noproxy", "*",
        "--globoff",
        "--connect-timeout", "10", "--max-time", "30", "--max-filesize", cap.ToString(CultureInfo.InvariantCulture),
        "--user-agent", "Mozilla/5.0 (Macintosh) dsh-proper/0.2",
      };
      args.AddRange(resolves);
      args.AddRange(new[] { "--dump-header", "-", "--output", "-", url.AbsoluteUri });
      Shell.ProcessResult result = await Shell.CaptureAsync("/usr/bin/curl", args, timeout: 32,
          maxOutputBytes: cap + 64_000, cancellationToken: cancellationToken).ConfigureAwait(false);
      if (result.TimedOut) throw ToolError.Failed("web request exceeded 30s");
      if (result.Status != 0 && !result.OutputLimited) {
        string detail = result.Stderr.Length > 0 ? result.Stderr : result.Stdout;
        throw ToolError.Failed($"web request failed: {(detail.Length > 500 ? detail.Substring(0, 500) : detail)}");
      }
      int cursor = 0;
      string headerText = "";
      string body = "";
      bool foundSplit = false;
      while (HeaderSeparator(result.Stdout, cursor, out int sepStart, out int sepLen)) {
        string block = result.Stdout.Substring(cursor, sepStart - cursor);
        if (IsInterimBlock(block)) {
          cursor = sepStart + sepLen;
          continue;
        }
        headerText = block;
        body = result.Stdout.Substring(sepStart + sepLen);
        foundSplit = true;
        break;
      }
      if (!foundSplit)
        throw ToolError.Failed("web response has no HTTP headers");
      if (Encoding.UTF8.GetByteCount(headerText) > 64_000)
        throw ToolError.Failed("web response headers exceed 64KB");
      string[] lines = headerText.Replace("\r\n", "\n").Split('\n');
      string statusLine = lines.Length > 0 ? lines[0] : "";
      string? statusToken = statusLine.Split(' ', StringSplitOptions.RemoveEmptyEntries)
          .Skip(1).FirstOrDefault();
      if (statusToken == null ||
          !int.TryParse(statusToken, NumberStyles.Integer, CultureInfo.InvariantCulture, out int status))
        throw ToolError.Failed("web response has an invalid status line");
      Dictionary<string, string> headers = new Dictionary<string, string>(StringComparer.Ordinal);
      foreach (string? line in lines.Skip(1)) {
        int colon = line.IndexOf(':');
        if (colon < 0) continue;
        string name = line.Substring(0, colon).Trim().ToLowerInvariant();
        string value = line.Substring(colon + 1).Trim();
        headers[name] = value;
      }
      if (status is >= 300 and < 400 && headers.TryGetValue("location", out string? location)) {
        Uri? next = null;
        try { next = new Uri(url, location); } catch (UriFormatException) { next = null; }
        if (next != null) {
          url = next;
          continue;
        }
      }
      byte[] data = Encoding.UTF8.GetBytes(body);
      return new WebResponse(status, url, headers,
          Encoding.UTF8.GetString(data, 0, Math.Min(cap, data.Length)));
    }
    throw ToolError.Failed("too many redirects");
  }

  private static async Task<(string Host, List<string> Addresses)> PublicAddresses(Uri url, CancellationToken cancellationToken) {
    string scheme = url.Scheme.ToLowerInvariant();
    string host = url.Host.ToLowerInvariant();
    if ((scheme != "http" && scheme != "https") || host.Length == 0 || url.UserInfo.Length > 0)
      throw ToolError.Failed("only http/https URLs without credentials are allowed");
    string connectionHost = host;
    if (host.EndsWith(".", StringComparison.Ordinal)) host = host.Substring(0, host.Length - 1);
    if (host == "localhost" || host.EndsWith(".localhost", StringComparison.Ordinal) ||
        host.EndsWith(".local", StringComparison.Ordinal) || host.EndsWith(".internal", StringComparison.Ordinal)) {
      throw ToolError.Failed("local/internal hosts are not allowed");
    }
    if (host.Contains(':')) throw ToolError.Failed("IPv6 literal hosts are not allowed");
    if (host.Contains("..") || !host.All(ch =>
            char.IsAscii(ch) && (char.IsAsciiLetterOrDigit(ch) || ch == '-' || ch == '.')))
      throw ToolError.Failed($"invalid host {host}");
    List<string> addrs = await ResolvedAddresses(host, cancellationToken).ConfigureAwait(false);
    if (addrs.Count == 0) throw ToolError.Failed($"cannot resolve host {host}");
    foreach (string a in addrs) {
      if (IsBlockedAddress(a))
        throw ToolError.Failed($"host {host} resolves to a non-public address ({a})");
    }
    return (connectionHost, addrs);
  }

  private static readonly SemaphoreSlim DnsGate = new(1, 1);

  private static async Task<List<string>> ResolvedAddresses(string host, CancellationToken cancellationToken) {
    await DnsGate.WaitAsync(cancellationToken).ConfigureAwait(false);
    try {
      return await Task.Run(() => ResolveHost(host), cancellationToken).ConfigureAwait(false);
    } finally {
      DnsGate.Release();
    }
  }

  private static List<string> ResolveHost(string host) {
    try {
      return Dns.GetHostAddresses(host).Select(a => a.ToString()).ToList();
    } catch {
      return new List<string>();
    }
  }

  public static bool IsBlockedAddress(string rawAddress) {
    string addr = rawAddress.Trim('[', ']');
    int pct = addr.IndexOf('%');
    if (pct >= 0) addr = addr.Substring(0, pct);
    if (InetPton.TryParseIPv4(addr, out byte[]? b4))
      return IsBlockedIPv4(b4);
    if (InetPton.TryParseIPv6(addr, out byte[]? b)) {
      if (b.All(x => x == 0)) return true;
      if (b[..15].All(x => x == 0) && b[15] == 1) return true;
      if (b[..10].All(x => x == 0) && b[10] == 0xff && b[11] == 0xff)
        return IsBlockedIPv4(b[12..]);
      if (b[..12].All(x => x == 0))
        return IsBlockedIPv4(b[12..]);
      if (b[..12].SequenceEqual(new byte[] { 0x00, 0x64, 0xff, 0x9b, 0, 0, 0, 0, 0, 0, 0, 0 }))
        return IsBlockedIPv4(b[12..]);
      if (b[..6].SequenceEqual(new byte[] { 0x00, 0x64, 0xff, 0x9b, 0, 1 })) return true;
      if (b[0] == 0x01 && b[1..8].All(x => x == 0)) return true;
      if (b[0] == 0x20 && b[1] == 0x01 && b[2] <= 0x01) return true;
      if (b[0] == 0x20 && b[1] == 0x02)
        return IsBlockedIPv4(b[2..6]);
      if (b[0] == 0x20 && b[1] == 0x01 && b[2] == 0x0d && b[3] == 0xb8) return true;
      if (b[0] == 0x3f && (b[1] & 0xf0) == 0xf0) return true;
      if (b[0] == 0xfe && (b[1] & 0xc0) == 0x80) return true;
      if ((b[0] & 0xfe) == 0xfc) return true;
      if (b[0] == 0xff) return true;
      return false;
    }
    return true;
  }

  private static bool IsBlockedIPv4(byte[] b) {
    if (b.Length != 4) return true;
    (byte a, byte c) = (b[0], b[1]);
    return a == 0 || a == 10 || a == 127 || (a == 100 && c is >= 64 and <= 127)
        || (a == 169 && c == 254) || (a == 172 && c is >= 16 and <= 31)
        || (a == 192 && c == 168) || (a == 192 && c == 0 && (b[2] == 0 || b[2] == 2))
        || (a == 192 && c == 88 && b[2] == 99)
        || (a == 198 && (c == 18 || c == 19)) || a >= 224
        || (a == 198 && c == 51 && b[2] == 100) || (a == 203 && c == 0 && b[2] == 113);
  }
}
