using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json.Nodes;

namespace Dsh;

public struct SSELineReader {
  private List<byte>? _buffer;

  public SSELineReader() => _buffer = new List<byte>();

  private List<byte> Buf => _buffer ??= new List<byte>();

  public string? Append(byte b) {
    List<byte> buf = Buf;
    if (b != 0x0A) { buf.Add(b); return null; }
    if (buf.Count > 0 && buf[^1] == 0x0D) buf.RemoveAt(buf.Count - 1);
    string line = Encoding.UTF8.GetString(buf.ToArray());
    buf.Clear();
    return line;
  }

  public List<string> Append(byte[] chunk) {
    List<string> lines = new List<string>();
    List<byte> buf = Buf;
    int start = 0;
    for (int i = 0; i < chunk.Length; i++) {
      if (chunk[i] != 0x0A) continue;
      for (int j = start; j < i; j++) buf.Add(chunk[j]);
      if (buf.Count > 0 && buf[^1] == 0x0D) buf.RemoveAt(buf.Count - 1);
      lines.Add(Encoding.UTF8.GetString(buf.ToArray()));
      buf.Clear();
      start = i + 1;
    }
    for (int j = start; j < chunk.Length; j++) buf.Add(chunk[j]);
    return lines;
  }

  public string? Finish() {
    List<byte> buf = Buf;
    if (buf.Count == 0) return null;
    string line = Encoding.UTF8.GetString(buf.ToArray());
    buf.Clear();
    return line;
  }
}

public abstract record StreamEvent {
  public sealed record Text(string Content) : StreamEvent;
  public sealed record Reasoning(string Content) : StreamEvent;
  public sealed record ToolCall(int Index, string? Id, string? Name, string? ArgsDelta) : StreamEvent;
  public sealed record Usage(int Prompt, int Completion) : StreamEvent;
  public sealed record Done() : StreamEvent;
}

public sealed class ClientError : Exception {
  public enum Kind { NoApiKey, Http, InvalidURL, EmptyModels, InsecureEndpoint }

  public Kind ErrorKind { get; }
  public int Code { get; }
  public string Body { get; }

  private ClientError(Kind kind, string message, int code = 0, string body = "") : base(message) {
    ErrorKind = kind;
    Code = code;
    Body = body;
  }

  public static ClientError NoApiKey(string provider = "deepseek") =>
      new(Kind.NoApiKey, $"No {ProviderPreset.NameOf(provider)} API key. Set one in Settings.");
  public static ClientError Http(int code, string body) => new(Kind.Http, $"HTTP {code}: {Prefix(body, 500)}", code, body);
  public static ClientError InvalidURL => new(Kind.InvalidURL, "Enter a valid HTTP or HTTPS API base URL in Settings.");
  public static ClientError EmptyModels => new(Kind.EmptyModels, "The API returned no models. Check your key and endpoint, then refresh.");
  public static ClientError InsecureEndpoint => new(Kind.InsecureEndpoint,
      "Refusing to send the API key over plaintext HTTP to a non-localhost endpoint. Use HTTPS, or a localhost endpoint for a local proxy.");

  private static string Prefix(string s, int n) => s.Length <= n ? s : s.Substring(0, n);

  public override bool Equals(object? obj) => obj is ClientError o && o.ErrorKind == ErrorKind && o.Code == Code && o.Body == Body;
  public override int GetHashCode() => HashCode.Combine(ErrorKind, Code, Body);
}

internal static class InetPton {
  public static bool TryParseIPv4(string s, out byte[] b) {
    b = new byte[4];
    string[] parts = s.Split('.');
    if (parts.Length != 4) return false;
    for (int i = 0; i < 4; i++) {
      string p = parts[i];
      if (p.Length == 0 || p.Length > 3) return false;
      int v = 0;
      foreach (char ch in p) {
        if (ch < '0' || ch > '9') return false;
        v = v * 10 + (ch - '0');
        if (v > 255) return false;
      }
      b[i] = (byte)v;
    }
    return true;
  }

  public static bool TryParseIPv6(string s, out byte[] b) {
    b = new byte[16];
    if (s.Length == 0) return false;
    byte[]? v4 = null;
    string h = s;
    int lastColon = s.LastIndexOf(':');
    if (lastColon >= 0 && s.Substring(lastColon + 1).Contains('.')) {
      if (!TryParseIPv4(s.Substring(lastColon + 1), out v4)) return false;
      h = s.Substring(0, lastColon);
      if (h.Length == 0) return false;
    }
    string[] segs = h.Split(new[] { "::" }, StringSplitOptions.None);
    if (segs.Length > 2) return false;
    bool compressed = segs.Length == 2;
    List<ushort>? left = ParseGroups(segs[0]);
    if (left == null) return false;
    List<ushort>? right = null;
    if (compressed) {
      right = ParseGroups(segs[1]);
      if (right == null) return false;
    }
    int v4Groups = v4 == null ? 0 : 2;
    int need = 8 - v4Groups;
    int explicitCount = left.Count + (right?.Count ?? 0);
    if (compressed) {
      if (explicitCount >= need) return false;
    } else if (explicitCount != need) return false;
    List<ushort> all = new List<ushort>(left);
    if (compressed) {
      for (int k = explicitCount; k < need; k++) all.Add(0);
      all.AddRange(right!);
    }
    for (int k = 0; k < all.Count; k++) {
      b[2 * k] = (byte)(all[k] >> 8);
      b[2 * k + 1] = (byte)(all[k] & 0xff);
    }
    if (v4 != null) Array.Copy(v4, 0, b, 12, 4);
    return true;
  }

  private static List<ushort>? ParseGroups(string s) {
    if (s.Length == 0) return new List<ushort>();
    string[] parts = s.Split(':');
    List<ushort> groups = new List<ushort>(parts.Length);
    foreach (string p in parts) {
      if (p.Length == 0 || p.Length > 4) return null;
      int v = 0;
      foreach (char ch in p) {
        int d = ch switch {
          >= '0' and <= '9' => ch - '0',
          >= 'a' and <= 'f' => ch - 'a' + 10,
          >= 'A' and <= 'F' => ch - 'A' + 10,
          _ => -1,
        };
        if (d < 0) return null;
        v = v * 16 + d;
      }
      groups.Add((ushort)v);
    }
    return groups;
  }
}

public class Config {
  public string BaseURL { get; set; } = "https://api.deepseek.com";
  public string ApiKey { get; set; } = "";
  public string Model { get; set; } = "";
  public double? Temperature { get; set; } = null;
  public int? MaxTokens { get; set; } = null;
}

public sealed class DeepSeekClient : IDisposable {
  public Config Config { get; set; } = new();

  private readonly RedirectGuard _guard;
  private readonly HttpClient _client;
  private readonly Lazy<HttpClient> _streamClient;

  public DeepSeekClient(HttpMessageHandler? handler = null) {
    HttpMessageHandler? injected = handler ?? (Preview.Enabled ? Preview.Handler : null);
    HttpMessageHandler inner = injected ?? new SocketsHttpHandler();
    if (inner is SocketsHttpHandler socks) socks.AllowAutoRedirect = false;
    _guard = new RedirectGuard(inner);
    _client = new HttpClient(_guard) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };
    _streamClient = new Lazy<HttpClient>(() => new HttpClient(_guard, disposeHandler: false) { Timeout = System.Threading.Timeout.InfiniteTimeSpan });
  }

  private HttpClient StreamClient => _streamClient.Value;

  public void Dispose() {
    _client.Dispose();
    if (_streamClient.IsValueCreated) _streamClient.Value.Dispose();
    _guard.Dispose();
  }

  public static bool IsLoopbackHost(string host) {
    string h = host.ToLowerInvariant();
    if (h == "localhost" || h.EndsWith(".localhost", StringComparison.Ordinal)) return true;
    if (InetPton.TryParseIPv4(h, out byte[]? b4)) return b4[0] == 127;
    if (InetPton.TryParseIPv6(h, out byte[]? b6)) {
      if (b6[..15].All(x => x == 0) && b6[15] == 1) return true;
      return b6[..10].All(x => x == 0) && b6[10] == 0xff && b6[11] == 0xff
          && b6[12] == 127;
    }
    return false;
  }

  public Uri Endpoint(string path) {
    string trimmed = Config.BaseURL.Trim();
    if (!Uri.TryCreate(trimmed, UriKind.Absolute, out Uri? baseUri) ||
        (baseUri.Scheme != "http" && baseUri.Scheme != "https") ||
        string.IsNullOrEmpty(baseUri.Host))
      throw ClientError.InvalidURL;
    if (baseUri.Scheme == "http" && !IsLoopbackHost(baseUri.Host))
      throw ClientError.InsecureEndpoint;
    string b = baseUri.AbsoluteUri;
    if (!b.EndsWith("/", StringComparison.Ordinal)) b += "/";
    return new Uri(b + path, UriKind.Absolute);
  }

  public async Task<List<string>> Models(CancellationToken cancellationToken = default) {
    Config cfg = Config;
    if (cfg.ApiKey.Length == 0) throw ClientError.NoApiKey(Settings.Shared.Provider);
    Uri url = Endpoint("models");
    using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
    cts.CancelAfter(TimeSpan.FromSeconds(20));
    using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url);
    req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {cfg.ApiKey}");
    using HttpResponseMessage resp = await _client.SendAsync(req, cts.Token).ConfigureAwait(false);
    byte[] data = await resp.Content.ReadAsByteArrayAsync(cts.Token).ConfigureAwait(false);
    string bodyText = Encoding.UTF8.GetString(data);
    if (!resp.IsSuccessStatusCode)
      throw ClientError.Http((int)resp.StatusCode, bodyText);
    JsonObject root = JsonNode.Parse(bodyText) as JsonObject
        ?? throw new FormatException("invalid /models response");
    List<string> ids = new List<string>();
    if (root["data"] is JsonArray arr) {
      foreach (JsonNode? item in arr) {
        if (item is JsonObject m && m["id"] is JsonValue idv && idv.TryGetValue<string>(out string? id) && id != null)
          ids.Add(id);
      }
    }
    ids.Sort(StringComparer.Ordinal);
    if (ids.Count == 0) throw ClientError.EmptyModels;
    return ids.Distinct(StringComparer.Ordinal).OrderBy(x => x, StringComparer.Ordinal).ToList();
  }

  public async IAsyncEnumerable<StreamEvent> Stream(
      List<WireMessage> messages,
      List<ToolSpec>? tools,
      [EnumeratorCancellation] CancellationToken cancellationToken = default) {
    Config cfg = Config;
    Uri url = Endpoint("chat/completions");
    if (cfg.ApiKey.Length == 0) throw ClientError.NoApiKey(Settings.Shared.Provider);

    JsonObject body = new JsonObject {
      ["model"] = cfg.Model,
      ["messages"] = EncodeMessages(messages),
      ["stream"] = true,
    };
    if (tools is { Count: > 0 }) {
      JsonArray arr = new JsonArray();
      foreach (ToolSpec t in tools) arr.Add(t.Wire());
      body["tools"] = arr;
    }
    if (cfg.Temperature is double temp) body["temperature"] = temp;
    if (cfg.MaxTokens is int maxTok) body["max_tokens"] = maxTok;

    using HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url);
    req.Headers.TryAddWithoutValidation("Authorization", $"Bearer {cfg.ApiKey}");
    ByteArrayContent content = new ByteArrayContent(Encoding.UTF8.GetBytes(Json.Compact(body)));
    content.Headers.ContentType = new MediaTypeHeaderValue("application/json");
    req.Content = content;

    IAsyncEnumerable<StreamEvent> inner = ReadStream(req, cancellationToken);
    await using IAsyncEnumerator<StreamEvent> en = inner.GetAsyncEnumerator(cancellationToken);
    while (true) {
      StreamEvent? ev;
      bool has;
      bool cancelled = false;
      try {
        has = await en.MoveNextAsync().ConfigureAwait(false);
        ev = has ? en.Current : null;
      } catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested) {
        cancelled = true;
        has = false;
        ev = null;
      }
      if (cancelled) {
        yield return new StreamEvent.Done();
        break;
      }
      if (!has) break;
      yield return ev!;
    }
  }

  private async IAsyncEnumerable<StreamEvent> ReadStream(HttpRequestMessage req,
      [EnumeratorCancellation] CancellationToken cancellationToken = default) {
    using CancellationTokenSource timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(600));
    using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeoutCts.Token);
    HttpResponseMessage? response = null;
    string errText = "";
    SSELineReader reader = new SSELineReader();
    bool sawDone = false;
    int status = 0;
    try {
      response = await StreamClient.SendAsync(req, HttpCompletionOption.ResponseHeadersRead, linked.Token)
          .ConfigureAwait(false);
      status = (int)response.StatusCode;
      await using Stream stream = await response.Content.ReadAsStreamAsync(linked.Token).ConfigureAwait(false);
      byte[] buffer = new byte[65_536];
      while (true) {
        int n = await stream.ReadAsync(buffer.AsMemory(0, buffer.Length), linked.Token).ConfigureAwait(false);
        if (n == 0) break;
        if (status is < 200 or >= 300) {
          errText += Encoding.UTF8.GetString(buffer, 0, n);
          if (errText.Length > 4000) errText = errText.Substring(0, 4000);
          continue;
        }
        foreach (string line in reader.Append(buffer[..n])) {
          List<StreamEvent> events = new List<StreamEvent>();
          if (HandleSseLine(line, status, events)) sawDone = true;
          foreach (StreamEvent ev in events) yield return ev;
          if (sawDone) break;
        }
        if (sawDone) break;
      }
    } finally {
      response?.Dispose();
    }

    if (response == null) throw ClientError.Http(-1, "no response");
    if (status is < 200 or >= 300)
      throw ClientError.Http(status, errText);
    if (!cancellationToken.IsCancellationRequested && !sawDone) {
      string? line = reader.Finish();
      if (line != null) {
        List<StreamEvent> events = new List<StreamEvent>();
        HandleSseLine(line, status, events);
        foreach (StreamEvent ev in events) yield return ev;
      }
    }
    yield return new StreamEvent.Done();
  }

  private static HttpRequestMessage? ValidatedRedirect(HttpRequestMessage original, HttpRequestMessage current, Uri newUri) {
    string scheme = newUri.Scheme;
    if ((scheme != "http" && scheme != "https") || string.IsNullOrEmpty(newUri.Host)) return null;
    if (scheme == "http" && !IsLoopbackHost(newUri.Host)) return null;
    HttpRequestMessage req = new HttpRequestMessage(current.Method, newUri);
    if (current.Content != null) {
      byte[] bytes = current.Content.ReadAsByteArrayAsync().GetAwaiter().GetResult();
      req.Content = new ByteArrayContent(bytes);
      foreach (KeyValuePair<string, IEnumerable<string>> h in current.Content.Headers) req.Content.Headers.TryAddWithoutValidation(h.Key, h.Value);
    }
    foreach (KeyValuePair<string, IEnumerable<string>> h in current.Headers) req.Headers.TryAddWithoutValidation(h.Key, h.Value);
    bool sameHost = newUri.Host.ToLowerInvariant() == original.RequestUri?.Host.ToLowerInvariant();
    if (sameHost) {
      if (!req.Headers.Contains("Authorization") &&
          original.Headers.TryGetValues("Authorization", out IEnumerable<string>? auth))
        req.Headers.TryAddWithoutValidation("Authorization", auth);
    } else {
      req.Headers.Remove("Authorization");
    }
    return req;
  }

  private sealed class RedirectGuard : DelegatingHandler {
    private const int MaxRedirects = 16;

    public RedirectGuard(HttpMessageHandler inner) : base(inner) { }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      HttpRequestMessage original = request;
      HttpRequestMessage current = request;
      for (int i = 0; ; i++) {
        HttpResponseMessage resp = await base.SendAsync(current, cancellationToken).ConfigureAwait(false);
        int code = (int)resp.StatusCode;
        if (code is >= 300 and < 400 && resp.Headers.Location is { } location &&
            Uri.TryCreate(current.RequestUri, location, out Uri? newUri)) {
          if (i >= MaxRedirects) throw new HttpRequestException("too many redirects");
          HttpRequestMessage? validated = ValidatedRedirect(original, current, newUri);
          if (validated == null)
            throw new HttpRequestException($"redirect to {newUri} refused by the redirect guard");
          current = validated;
          continue;
        }
        return resp;
      }
    }
  }

  private static bool HandleSseLine(string line, int statusCode, List<StreamEvent> events) {
    if (!line.StartsWith("data:", StringComparison.Ordinal)) return false;
    string payload = line.Substring(5).Trim();
    if (payload == "[DONE]") return true;
    if (Json.Parse(payload) is not JsonObject chunk) return false;
    if (chunk.TryGetPropertyValue("error", out JsonNode? err) && err != null)
      throw ClientError.Http(statusCode, Json.Compact(err));
    HandleChunk(chunk, events);
    return false;
  }

  private static void HandleChunk(JsonObject chunk, List<StreamEvent> events) {
    if (chunk["usage"] is JsonObject usage &&
        AsInt(usage["prompt_tokens"]) is int p && AsInt(usage["completion_tokens"]) is int comp) {
      events.Add(new StreamEvent.Usage(p, comp));
    }
    if (chunk["choices"] is not JsonArray choices || choices.Count == 0) return;
    if (choices[0] is not JsonObject first) return;
    if (first["delta"] is not JsonObject delta) return;

    if (delta["reasoning_content"] is JsonValue rv && rv.TryGetValue<string>(out string? r) && r != null && r.Length > 0)
      events.Add(new StreamEvent.Reasoning(r));
    if (delta["content"] is JsonValue cv && cv.TryGetValue<string>(out string? c) && c != null && c.Length > 0)
      events.Add(new StreamEvent.Text(c));
    if (delta["tool_calls"] is JsonArray calls) {
      foreach (JsonNode? callNode in calls) {
        if (callNode is not JsonObject call) continue;
        int idx = AsInt(call["index"]) ?? 0;
        JsonObject? f = call["function"] as JsonObject;
        events.Add(new StreamEvent.ToolCall(idx, NonEmpty(call["id"]), NonEmpty(f?["name"]), NonEmpty(f?["arguments"])));
      }
    }
  }

  private static string? NonEmpty(JsonNode? v)
      => v is JsonValue jv && jv.TryGetValue<string>(out string? s) && s != null && s.Length > 0 ? s : null;

  private static int? AsInt(JsonNode? node) {
    if (node is not JsonValue v) return null;
    if (v.TryGetValue<int>(out int i)) return i;
    if (v.TryGetValue<long>(out long l)) return (int)l;
    if (v.TryGetValue<double>(out double d) && d == Math.Floor(d)) return (int)d;
    return null;
  }

  public static JsonArray EncodeMessages(IReadOnlyList<WireMessage> msgs) {
    JsonArray arr = new JsonArray();
    foreach (WireMessage m in msgs) {
      JsonObject o = new JsonObject {
        ["role"] = m.Role switch {
          Role.System => "system",
          Role.User => "user",
          Role.Assistant => "assistant",
          Role.Tool => "tool",
          _ => "user",
        }
      };
      if (m.Content is string c) {
        o["content"] = (c.Length == 0 && m.Role == Role.Tool) ? "(no output)" : c;
      } else if (m.Role == Role.Tool) {
        o["content"] = "(no output)";
      }
      if (m.Role == Role.Assistant && m.Content == null) o["content"] = "";
      if (m.ToolCalls is { Count: > 0 }) {
        JsonArray tcs = new JsonArray();
        foreach (WireToolCall tc in m.ToolCalls) {
          tcs.Add(new JsonObject {
            ["id"] = tc.Id,
            ["type"] = tc.Type,
            ["function"] = new JsonObject {
              ["name"] = tc.Function.Name,
              ["arguments"] = tc.Function.Arguments,
            },
          });
        }
        o["tool_calls"] = tcs;
      }
      if (m.ToolCallId != null) o["tool_call_id"] = m.ToolCallId;
      if (m.Name != null) o["name"] = m.Name;
      arr.Add(o);
    }
    return arr;
  }
}
