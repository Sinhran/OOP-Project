using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace Dsh;

public static class Json {
  private static readonly JsonSerializerOptions PrettySorted = new() {
    WriteIndented = true,
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    DictionaryKeyPolicy = null,
    TypeInfoResolver = new SortedKeyResolver(),
  };

  private static readonly JsonSerializerOptions CompactOpts = new() {
    Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
  };

  public static JsonObject Object(string s) {
    try {
      JsonNode? node = JsonNode.Parse(s);
      if (node is JsonObject o) return o;
      return new JsonObject();
    } catch { return new JsonObject(); }
  }

  public static JsonNode? Parse(string s) {
    try { return JsonNode.Parse(s); } catch { return null; }
  }

  public static string String(JsonNode? o) {
    if (o is null) return "null";
    try { return o.ToJsonString(PrettySorted); } catch { return o.ToString(); }
  }

  public static string Compact(JsonNode? o) {
    if (o is null) return "null";
    try { return o.ToJsonString(CompactOpts); } catch { return o.ToString(); }
  }

  public static string Compact<T>(T value) => JsonSerializer.Serialize(value, CompactOpts);

  public static string Serialize<T>(T value) => JsonSerializer.Serialize(value, CompactOpts);

  public static T? Deserialize<T>(string json) {
    try { return JsonSerializer.Deserialize<T>(json, CompactOpts); } catch { return default; }
  }

  private sealed class SortedKeyResolver : System.Text.Json.Serialization.Metadata.DefaultJsonTypeInfoResolver {
    public override System.Text.Json.Serialization.Metadata.JsonTypeInfo GetTypeInfo(Type type, JsonSerializerOptions options) {
      JsonTypeInfo info = base.GetTypeInfo(type, options);
      if (info.Kind == System.Text.Json.Serialization.Metadata.JsonTypeInfoKind.Object && info.Type == typeof(JsonObject)) {
      }
      return info;
    }
  }
}

public sealed class SortedJsonNodeConverter : JsonConverter<JsonNode> {
  public override JsonNode? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
      => JsonNode.Parse(ref reader);

  public override void Write(Utf8JsonWriter writer, JsonNode? value, JsonSerializerOptions options) {
    if (value is null) { writer.WriteNullValue(); return; }
    WriteSorted(writer, value);
  }

  private static void WriteSorted(Utf8JsonWriter writer, JsonNode node) {
    switch (node) {
      case JsonObject obj:
        writer.WriteStartObject();
        foreach (KeyValuePair<string, JsonNode?> kv in obj.OrderBy(kv => kv.Key, StringComparer.Ordinal)) {
          writer.WritePropertyName(kv.Key);
          if (kv.Value is null) writer.WriteNullValue(); else WriteSorted(writer, kv.Value);
        }
        writer.WriteEndObject();
        break;
      case JsonArray arr:
        writer.WriteStartArray();
        foreach (JsonNode? item in arr) { if (item is null) writer.WriteNullValue(); else WriteSorted(writer, item); }
        writer.WriteEndArray();
        break;
      default:
        node.WriteTo(writer, options: null);
        break;
    }
  }
}

public static class JsonObjectExtensions {
  public static string? Str(this JsonObject o, string key)
      => o.TryGetPropertyValue(key, out JsonNode? v) && v is JsonValue jv && jv.TryGetValue<string>(out string? s) ? s : null;

  public static int? Int(this JsonObject o, string key) {
    if (!o.TryGetPropertyValue(key, out JsonNode? v) || v is null) return null;
    if (v is JsonValue jv) {
      if (jv.TryGetValue<int>(out int i)) return i;
      if (jv.TryGetValue<double>(out double d)) return (int)d;
      if (jv.TryGetValue<long>(out long l)) return (int)l;
      if (jv.TryGetValue<bool>(out bool b)) return b ? 1 : 0;
    }
    return null;
  }

  public static bool Bool(this JsonObject o, string key) {
    if (!o.TryGetPropertyValue(key, out JsonNode? v) || v is null) return false;
    if (v is JsonValue jv) {
      if (jv.TryGetValue<bool>(out bool b)) return b;
      if (jv.TryGetValue<int>(out int i)) return i != 0;
      if (jv.TryGetValue<double>(out double d)) return d != 0;
    }
    return false;
  }

  public static JsonObject? Obj(this JsonObject o, string key)
      => o.TryGetPropertyValue(key, out JsonNode? v) ? v as JsonObject : null;

  public static JsonArray? Arr(this JsonObject o, string key)
      => o.TryGetPropertyValue(key, out JsonNode? v) ? v as JsonArray : null;
}

public static class StringExtensions {
  public static string ExpandingTilde(this string path) {
    if (path == "~") return Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
    if (path.StartsWith("~/", StringComparison.Ordinal))
      return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), path.Substring(2));
    return path;
  }
}
