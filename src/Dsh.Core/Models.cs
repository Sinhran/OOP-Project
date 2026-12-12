using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Dsh;

public enum Role { System, User, Assistant, Tool }

public class WireMessage {
  public Role Role { get; set; }
  public string? Content { get; set; } = null;
  [JsonPropertyName("reasoning_content")] public string? ReasoningContent { get; set; } = null;
  [JsonPropertyName("tool_calls")] public List<WireToolCall>? ToolCalls { get; set; } = null;
  [JsonPropertyName("tool_call_id")] public string? ToolCallId { get; set; } = null;
  public string? Name { get; set; } = null;
}

public class WireToolCall {
  public string Id { get; set; } = "";
  public string Type { get; set; } = "function";
  public WireFunction Function { get; set; } = new();

  public class WireFunction {
    public string Name { get; set; } = "";
    public string Arguments { get; set; } = "";
  }
}

public class ToolSpec {
  public string Name { get; set; } = "";
  public string Description { get; set; } = "";
  public JsonObject Parameters { get; set; } = new();

  public JsonObject Wire() => new() {
    ["type"] = "function",
    ["function"] = new JsonObject {
      ["name"] = Name,
      ["description"] = Description,
      ["parameters"] = Parameters.DeepClone(),
    },
  };
}

public enum StepStatus { Pending, Running, Ok, Denied, Error, Waiting }

public enum StepKind { Tool, Approval, Note }

public class Step {
  public Guid Id { get; set; } = Guid.NewGuid();
  public StepKind Kind { get; set; } = StepKind.Tool;
  public string Name { get; set; } = "";
  public string Payload { get; set; } = "";
  public string Result { get; set; } = "";
  public StepStatus Status { get; set; } = StepStatus.Pending;
  [JsonPropertyName("durationMS")] public int DurationMS { get; set; } = 0;
  public bool Expanded { get; set; } = false;
}

public class Message {
  public Guid Id { get; set; } = Guid.NewGuid();
  public Role Role { get; set; }
  public string Content { get; set; } = "";
  public string Reasoning { get; set; } = "";
  public List<Step> Steps { get; set; } = new();
  public DateTimeOffset Time { get; set; } = DateTimeOffset.UtcNow;
  public int Turn { get; set; } = 0;
}

public class FileChange {
  public Guid Id { get; set; } = Guid.NewGuid();
  public string Path { get; set; } = "";
  public string Before { get; set; } = "";
  public string After { get; set; } = "";
  public int Turn { get; set; }
  public DateTimeOffset Time { get; set; } = DateTimeOffset.UtcNow;
  public bool? Created { get; set; } = null;
  public bool? Restorable { get; set; } = null;

  public FileChange() { }

  public FileChange(string path, string before, string after, int turn,
      bool? created = null, bool? restorable = null) {
    Path = path; Before = before; After = after; Turn = turn;
    Created = created; Restorable = restorable;
  }
}

public class Session {
  public Guid Id { get; set; } = Guid.NewGuid();
  public string Title { get; set; } = "";
  public DateTimeOffset Created { get; set; } = DateTimeOffset.UtcNow;
  public DateTimeOffset Updated { get; set; } = DateTimeOffset.UtcNow;
  public string Workspace { get; set; } = "";
  public string Model { get; set; } = "";
  public List<Message> Messages { get; set; } = new();
  public List<WireMessage> Wire { get; set; } = new();
  public List<FileChange> Changes { get; set; } = new();
  [JsonPropertyName("scheduledTaskID")] public Guid? ScheduledTaskID { get; set; } = null;
  public bool Running { get; set; } = false;
}

public class TaskRun {
  public Guid Id { get; set; } = Guid.NewGuid();
  public DateTimeOffset Date { get; set; } = DateTimeOffset.UtcNow;
  [JsonPropertyName("sessionID")] public Guid SessionID { get; set; }
  public TaskRunStatus Status { get; set; } = TaskRunStatus.Running;
  public string? Message { get; set; } = null;
}

[JsonConverter(typeof(TaskRunStatusConverter))]
public enum TaskRunStatus { Running, Ok, Error }

public sealed class TaskRunStatusConverter : JsonConverter<TaskRunStatus> {
  public override TaskRunStatus Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) {
    string? raw = reader.GetString();
    return raw switch {
      "ok" => TaskRunStatus.Ok,
      "running" => TaskRunStatus.Running,
      _ => TaskRunStatus.Error,
    };
  }

  public override void Write(Utf8JsonWriter writer, TaskRunStatus value, JsonSerializerOptions options)
      => writer.WriteStringValue(value switch {
        TaskRunStatus.Ok => "ok",
        TaskRunStatus.Running => "running",
        _ => "error",
      });
}

[JsonConverter(typeof(ScheduleConverter))]
public abstract class Schedule {
  public abstract string Summary { get; }
  public bool IsValid => IsValidAt(DateTimeOffset.UtcNow);
  public abstract bool IsValidAt(DateTimeOffset now);
  public abstract DateTimeOffset? NextFire(DateTimeOffset? now = null);

  public sealed class Interval : Schedule {
    public int Seconds { get; set; }
    public Interval() { }
    public Interval(int seconds) { Seconds = seconds; }
    public override string Summary => Seconds >= 3600 ? $"Every {Seconds / 3600}h"
        : Seconds >= 60 ? $"Every {Seconds / 60}m" : $"Every {Seconds}s";
    public override bool IsValidAt(DateTimeOffset now) => Seconds >= 60;
    public override DateTimeOffset? NextFire(DateTimeOffset? now = null) => (now ?? DateTimeOffset.UtcNow).AddSeconds(Seconds);
  }

  public sealed class Daily : Schedule {
    public int Hour { get; set; }
    public int Minute { get; set; }
    public string Tz { get; set; } = "";
    public Daily() { }
    public Daily(int hour, int minute, string tz) { Hour = hour; Minute = minute; Tz = tz; }
    public override string Summary => string.Format(CultureInfo.InvariantCulture, "Daily at {0:00}:{1:00} ({2})", Hour, Minute, Tz);
    public override bool IsValidAt(DateTimeOffset now) =>
        Hour is >= 0 and <= 23 && Minute is >= 0 and <= 59 && TryGetTimeZone(Tz, out _);
    public override DateTimeOffset? NextFire(DateTimeOffset? now = null)
        => Next(Hour, Minute, Tz, null, now ?? DateTimeOffset.UtcNow);
  }

  public sealed class Weekly : Schedule {
    public int Weekday { get; set; }
    public int Hour { get; set; }
    public int Minute { get; set; }
    public string Tz { get; set; } = "";
    public Weekly() { }
    public Weekly(int weekday, int hour, int minute, string tz) { Weekday = weekday; Hour = hour; Minute = minute; Tz = tz; }
    private static readonly string[] Days = ["", "Sun", "Mon", "Tue", "Wed", "Thu", "Fri", "Sat"];
    public override string Summary {
      get {
        string day = Weekday is >= 1 and <= 7 ? Days[Weekday] : $"invalid day {Weekday}";
        return string.Format(CultureInfo.InvariantCulture, "Weekly on {0} at {1:00}:{2:00} ({3})", day, Hour, Minute, Tz);
      }
    }
    public override bool IsValidAt(DateTimeOffset now) =>
        Weekday is >= 1 and <= 7 && Hour is >= 0 and <= 23 && Minute is >= 0 and <= 59 && TryGetTimeZone(Tz, out _);
    public override DateTimeOffset? NextFire(DateTimeOffset? now = null)
        => Next(Hour, Minute, Tz, Weekday, now ?? DateTimeOffset.UtcNow);
  }

  public sealed class Once : Schedule {
    public DateTimeOffset At { get; set; }
    public Once() { }
    public Once(DateTimeOffset at) { At = at; }
    public override string Summary => $"Once at {At.ToLocalTime():g}";
    public override bool IsValidAt(DateTimeOffset now) => At > now;
    public override DateTimeOffset? NextFire(DateTimeOffset? now = null) {
      DateTimeOffset n = now ?? DateTimeOffset.UtcNow;
      return At > n ? At : null;
    }
  }

  internal static bool TryGetTimeZone(string id, out TimeZoneInfo? zone) {
    try { zone = TimeZoneInfo.FindSystemTimeZoneById(id); return true; } catch { zone = null; return false; }
  }

  internal static DateTimeOffset? Next(int hour, int minute, string tz, int? weekday, DateTimeOffset now) {
    Calendar cal = CultureInfo.InvariantCulture.Calendar;
    TimeZoneInfo zone = TimeZoneInfo.Local;
    if (TryGetTimeZone(tz, out TimeZoneInfo? z) && z != null) zone = z;
    DateTimeOffset nowLocal = TimeZoneInfo.ConvertTime(now, zone);
    for (int offset = 0; offset < 8; offset++) {
      DateTime day = nowLocal.AddDays(offset).Date;
      DateTimeOffset candidate = new DateTimeOffset(day.Year, day.Month, day.Day, hour, minute, 0, zone.GetUtcOffset(day));
      if (candidate <= now) continue;
      if (weekday.HasValue) {
        int wd = (int)candidate.DayOfWeek + 1;
        if (wd != weekday.Value) continue;
      }
      return candidate;
    }
    return null;
  }

  public override bool Equals(object? obj) => obj is Schedule other && Summary == other.Summary && GetType() == other.GetType() &&
      Json.Compact(ToNode(this)) == Json.Compact(ToNode(other));
  public override int GetHashCode() => Json.Compact(ToNode(this)).GetHashCode();

  public static JsonObject ToNode(Schedule s) => s switch {
    Interval i => new JsonObject { ["interval"] = new JsonObject { ["seconds"] = i.Seconds } },
    Daily d => new JsonObject { ["daily"] = new JsonObject { ["hour"] = d.Hour, ["minute"] = d.Minute, ["tz"] = d.Tz } },
    Weekly w => new JsonObject { ["weekly"] = new JsonObject { ["weekday"] = w.Weekday, ["hour"] = w.Hour, ["minute"] = w.Minute, ["tz"] = w.Tz } },
    Once o => new JsonObject { ["once"] = new JsonObject { ["at"] = o.At } },
    _ => new JsonObject(),
  };
}

public sealed class ScheduleConverter : JsonConverter<Schedule> {
  public override Schedule? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options) {
    using JsonDocument doc = JsonDocument.ParseValue(ref reader);
    JsonElement root = doc.RootElement;
    if (root.ValueKind != JsonValueKind.Object || root.GetPropertyCount() == 0) return null;
    JsonProperty first = root.EnumerateObject().First();
    JsonElement payload = first.Value;
    switch (first.Name) {
      case "interval":
        return new Schedule.Interval(payload.GetProperty("seconds").GetInt32());
      case "daily":
        return new Schedule.Daily(payload.GetProperty("hour").GetInt32(), payload.GetProperty("minute").GetInt32(), payload.GetProperty("tz").GetString() ?? "");
      case "weekly":
        return new Schedule.Weekly(payload.GetProperty("weekday").GetInt32(), payload.GetProperty("hour").GetInt32(), payload.GetProperty("minute").GetInt32(), payload.GetProperty("tz").GetString() ?? "");
      case "once":
        return new Schedule.Once(DshJson.DateTimeOffsetConverter.GetDateTimeOffset(payload.GetProperty("at").GetString() ?? ""));
      default:
        return null;
    }
  }

  public override void Write(Utf8JsonWriter writer, Schedule value, JsonSerializerOptions options) {
    JsonObject node = Schedule.ToNode(value);
    node.WriteTo(writer);
  }
}

public class AutomationTask {
  public Guid Id { get; set; } = Guid.NewGuid();
  public string Title { get; set; } = "";
  public string Prompt { get; set; } = "";
  public string Workspace { get; set; } = "";
  public Schedule Schedule { get; set; } = new Schedule.Interval(3600);
  public bool Enabled { get; set; } = true;
  public DateTimeOffset? NextFire { get; set; }
  public List<TaskRun> Runs { get; set; } = new();
}

public enum PluginKind { Js, Native, Manifest }

public class PluginRecord {
  public string Id { get; set; } = "";
  public string Name { get; set; } = "";
  public string Version { get; set; } = "";
  [JsonPropertyName("desc")] public string Desc { get; set; } = "";
  public PluginKind Kind { get; set; }
  public bool Enabled { get; set; } = false;
  public string? Broken { get; set; } = null;
}

public class Attachment {
  public Guid Id { get; set; } = Guid.NewGuid();
  public string Path { get; set; } = "";
  public string Name { get; set; } = "";
  public string Kind { get; set; } = "";
  public string ExtractedText { get; set; } = "";
}

public enum Autonomy { Ask, AutoRead, AutoWrite, Full }

public static class AutonomyExtensions {
  private static readonly Autonomy[] All = { Autonomy.Ask, Autonomy.AutoRead, Autonomy.AutoWrite, Autonomy.Full };

  public static string Label(this Autonomy a) => a switch {
    Autonomy.Ask => "Ask for everything",
    Autonomy.AutoRead => "Auto-approve reads",
    Autonomy.AutoWrite => "Auto-approve reads + writes",
    Autonomy.Full => "Full autonomy",
    _ => "",
  };

  public static Autonomy CappedAt(this Autonomy self, Autonomy? cap) {
    if (cap is null) return self;
    int mine = Array.IndexOf(All, self);
    int limit = Array.IndexOf(All, cap.Value);
    if (mine < 0 || limit < 0) return self;
    return All[Math.Min(mine, limit)];
  }
}

public static class DshJson {
  public static readonly JsonSerializerOptions Options = Create();

  private static JsonSerializerOptions Create() {
    JsonSerializerOptions o = new JsonSerializerOptions {
      Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
      PropertyNamingPolicy = null,
      DefaultIgnoreCondition = JsonIgnoreCondition.Never,
      Converters = {
        new GuidConverter(),
        new DateTimeOffsetConverter(),
        new SortedJsonNodeConverter(),
        new JsonStringEnumConverter<Role>(JsonNamingPolicy.CamelCase),
        new JsonStringEnumConverter<StepStatus>(JsonNamingPolicy.CamelCase),
        new JsonStringEnumConverter<StepKind>(JsonNamingPolicy.CamelCase),
        new JsonStringEnumConverter<PluginKind>(JsonNamingPolicy.CamelCase),
        new JsonStringEnumConverter<Autonomy>(JsonNamingPolicy.CamelCase),
        new JsonStringEnumConverter<SandboxMode>(JsonNamingPolicy.CamelCase),
      },
    };
    return o;
  }

  public sealed class GuidConverter : JsonConverter<Guid> {
    public override Guid Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => Guid.Parse(reader.GetString() ?? Guid.Empty.ToString());
    public override void Write(Utf8JsonWriter writer, Guid value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToString("D").ToUpperInvariant());
  }

  public sealed class DateTimeOffsetConverter : JsonConverter<DateTimeOffset> {
    public override DateTimeOffset Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
        => GetDateTimeOffset(reader.GetString() ?? "");
    public override void Write(Utf8JsonWriter writer, DateTimeOffset value, JsonSerializerOptions options)
        => writer.WriteStringValue(value.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture));

    public static DateTimeOffset GetDateTimeOffset(string s) {
      if (DateTimeOffset.TryParse(s, CultureInfo.InvariantCulture,
              DateTimeStyles.AssumeUniversal | DateTimeStyles.AllowWhiteSpaces, out DateTimeOffset dto))
        return dto;
      return DateTimeOffset.UtcNow;
    }
  }
}
