using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Dsh;

public static class Keychain {
  public const string Service = "dsh-proper";

  public static string? Get(string key) => Lookup(key).Item1;

  public static (string?, int) Lookup(string key) => MacKeychain.Lookup(Service, key);

  public static int Set(string key, string value) => MacKeychain.Set(Service, key, value);

  private static class MacKeychain {
    private const string CF = "/System/Library/Frameworks/CoreFoundation.framework/CoreFoundation";
    private const string Sec = "/System/Library/Frameworks/Security.framework/Security";

    private const int ErrSecSuccess = 0;
    private const int ErrSecItemNotFound = -25300;
    private const int ErrSecDecode = -26275;

    private const uint Utf8 = 0x08000100;

    [DllImport(CF)]
    private static extern IntPtr CFStringCreateWithCString(IntPtr alloc, string s, uint encoding);

    [DllImport(Sec)]
    private static extern int SecItemCopyMatching(IntPtr query, out IntPtr result);

    [DllImport(Sec)]
    private static extern int SecItemAdd(IntPtr attributes, IntPtr result);

    [DllImport(Sec)]
    private static extern int SecItemUpdate(IntPtr query, IntPtr attributesToUpdate);

    [DllImport(Sec)]
    private static extern int SecItemDelete(IntPtr query);

    [DllImport(CF)]
    private static extern void CFRelease(IntPtr cf);

    [DllImport(CF)]
    private static extern IntPtr CFDataGetBytePtr(IntPtr data);

    [DllImport(CF)]
    private static extern nint CFDataGetLength(IntPtr data);

    [DllImport(CF)]
    private static extern IntPtr CFDataCreate(IntPtr alloc, byte[] bytes, nint length);

    [DllImport(CF)]
    private static extern IntPtr CFDictionaryCreateMutable(IntPtr alloc, nint capacity,
        IntPtr keyCallBacks, IntPtr valueCallBacks);

    [DllImport(CF)]
    private static extern void CFDictionarySetValue(IntPtr dict, IntPtr key, IntPtr value);

    [DllImport("libdl.dylib")]
    private static extern IntPtr dlsym(IntPtr handle, string symbol);

    private const long RtldDefault = -2;

    private static IntPtr Sym(string name) => dlsym(new IntPtr(RtldDefault), name);

    private static IntPtr Str(string s) => CFStringCreateWithCString(IntPtr.Zero, s, Utf8);

    private static readonly IntPtr BoolTrue = Marshal.ReadIntPtr(Sym("kCFBooleanTrue"));
    private static readonly IntPtr KeyCallBacks = Sym("kCFTypeDictionaryKeyCallBacks");
    private static readonly IntPtr ValueCallBacks = Sym("kCFTypeDictionaryValueCallBacks");

    private static readonly IntPtr kSecClass = Str("class");
    private static readonly IntPtr kSecClassGenericPassword = Str("genp");
    private static readonly IntPtr kSecAttrService = Str("svce");
    private static readonly IntPtr kSecAttrAccount = Str("acct");
    private static readonly IntPtr kSecReturnData = Str("r_Data");
    private static readonly IntPtr kSecValueData = Str("v_Data");
    private static readonly IntPtr kSecAttrAccessible = Str("pdmn");
    private static readonly IntPtr kSecAttrAccessibleWhenUnlocked = Str("ak");

    private static IntPtr Dict(params (IntPtr key, IntPtr value)[] pairs) {
      nint d = CFDictionaryCreateMutable(IntPtr.Zero, 0, KeyCallBacks, ValueCallBacks);
      foreach ((nint k, nint v) in pairs) CFDictionarySetValue(d, k, v);
      return d;
    }

    private static IntPtr Query(string service, string account, bool returnData) {
      List<(nint, nint)> pairs = new List<(IntPtr, IntPtr)> {
        (kSecClass, kSecClassGenericPassword),
        (kSecAttrService, Str(service)),
        (kSecAttrAccount, Str(account)),
      };
      if (returnData) pairs.Add((kSecReturnData, BoolTrue));
      return Dict(pairs.ToArray());
    }

    public static (string?, int) Lookup(string service, string key) {
      nint q = Query(service, key, returnData: true);
      int st = SecItemCopyMatching(q, out nint item);
      if (st != ErrSecSuccess || item == IntPtr.Zero) return (null, st);
      try {
        int len = (int)CFDataGetLength(item);
        nint ptr = CFDataGetBytePtr(item);
        byte[] bytes = new byte[len];
        Marshal.Copy(ptr, bytes, 0, len);
        return (System.Text.Encoding.UTF8.GetString(bytes), st);
      } catch { return (null, ErrSecDecode); } finally { CFRelease(item); }
    }

    public static int Set(string service, string key, string value) {
      nint q = Query(service, key, returnData: false);
      if (value.Length == 0) {
        int st = SecItemDelete(q);
        if (st != ErrSecSuccess && st != ErrSecItemNotFound)
          Console.Error.WriteLine($"Keychain delete failed: {st}");
        return st == ErrSecItemNotFound ? ErrSecSuccess : st;
      }
      byte[] data = System.Text.Encoding.UTF8.GetBytes(value);
      nint dataRef = CFDataCreate(IntPtr.Zero, data, (nint)data.Length);
      nint update = Dict((kSecValueData, dataRef));
      int stUpd = SecItemUpdate(q, update);
      CFRelease(update);
      if (stUpd == ErrSecItemNotFound) {
        nint add = Query(service, key, returnData: false);
        List<(nint, nint)> addPairs = new List<(IntPtr, IntPtr)> {
          (kSecClass, kSecClassGenericPassword),
          (kSecAttrService, Str(service)),
          (kSecAttrAccount, Str(key)),
          (kSecValueData, dataRef),
          (kSecAttrAccessible, kSecAttrAccessibleWhenUnlocked),
        };
        nint addDict = Dict(addPairs.ToArray());
        int addSt = SecItemAdd(addDict, IntPtr.Zero);
        CFRelease(addDict);
        CFRelease(dataRef);
        if (addSt != ErrSecSuccess)
          Console.Error.WriteLine($"Keychain add failed: {addSt}");
        return addSt;
      }
      if (stUpd != ErrSecSuccess)
        Console.Error.WriteLine($"Keychain update failed: {stUpd}");
      CFRelease(dataRef);
      return stUpd;
    }

    [DllImport(CF)]
    private static extern IntPtr CFDataCreate(IntPtr alloc, byte[] bytes, int length);
  }
}

public sealed class Settings {
  public static readonly Settings Shared = new();

  public static readonly (double Min, double Max) SidebarWidthRange = (220, 360);
  public static readonly (double Min, double Max) InspectorWidthRange = (240, 400);

  public static bool IsTestRun { get; set; } =
      Environment.GetEnvironmentVariable("XCTestConfigurationFilePath") != null ||
      Path.GetFileNameWithoutExtension(Environment.ProcessPath ?? "") == "xctest" ||
      Environment.GetEnvironmentVariable("DSH_TEST_RUN") == "1";

  public static bool PreviewEnabled => Preview.Enabled;

  public static string DefaultWorkspacePath =>
      Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "dsh-workspace");

  private static string SupportDirOverride { get; set; } = "";

  public static void SetSupportDirOverride(string? path) => SupportDirOverride = path ?? "";

  public static string SupportDir {
    get {
      string dir;
      if (!string.IsNullOrEmpty(SupportDirOverride))
        dir = SupportDirOverride;
      else if (PreviewEnabled || IsTestRun)
        dir = Path.Combine(Path.GetTempPath(), $"HarnessPreview-{Environment.ProcessId}");
      else {
        string baseDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrEmpty(baseDir)) baseDir = Path.GetTempPath();
        dir = Path.Combine(baseDir, "dsh-proper");
      }
      Directory.CreateDirectory(dir);
      return dir;
    }
  }

  public static string PluginsDir { get { string d = Path.Combine(SupportDir, "plugins"); Directory.CreateDirectory(d); return d; } }
  public static string SessionsDir { get { string d = Path.Combine(SupportDir, "sessions"); Directory.CreateDirectory(d); return d; } }
  public string SqlConnectionString {
    get {
      string? env = Environment.GetEnvironmentVariable("DSH_SQL_CONNECTION");
      if (!string.IsNullOrWhiteSpace(env)) return env;
      lock (_gate) {
        if (_store.TryGetPropertyValue("sqlConnectionString", out JsonNode? v) && v is JsonValue jv && jv.TryGetValue<string>(out string? s) && !string.IsNullOrWhiteSpace(s))
          return s;
      }
      return "Server=localhost,1433;Database=DshSessions;User Id=sa;Password=YourStrong@Passw0rd;TrustServerCertificate=True;";
    }
  }
  public static string TasksFile => Path.Combine(SupportDir, "automations.json");
  public static string McpFile => Path.Combine(SupportDir, "mcp.json");
  public static string SettingsFile => Path.Combine(SupportDir, "settings.json");

  private readonly object _gate = new();
  private JsonObject _store;

  private Settings() {
    _store = LoadStore();
  }

  private static JsonObject LoadStore() {
    try {
      if (File.Exists(SettingsFile)) {
        JsonNode? node = Json.Parse(File.ReadAllText(SettingsFile));
        if (node is JsonObject o) return o;
      }
    } catch { }
    return new JsonObject();
  }

  private void Persist() {
    lock (_gate) {
      try {
        string tmp = SettingsFile + ".tmp";
        File.WriteAllText(tmp, Json.String(_store));
        File.Move(tmp, SettingsFile, overwrite: true);
      } catch { }
    }
  }

  private string Get(string key, string defaultValue) {
    lock (_gate)
      return _store.TryGetPropertyValue(key, out JsonNode? v) && v is JsonValue jv && jv.TryGetValue<string>(out string? s) && s != null ? s : defaultValue;
  }

  private void Set(string key, string value) {
    lock (_gate) { _store[key] = value; }
    Persist();
    Changed?.Invoke();
  }

  private T GetEnum<T>(string key, T defaultValue) where T : struct, Enum {
    lock (_gate) {
      if (_store.TryGetPropertyValue(key, out JsonNode? v) && v is JsonValue jv && jv.TryGetValue<string>(out string? s)
          && Enum.TryParse<T>(s, ignoreCase: true, out T e))
        return e;
      return defaultValue;
    }
  }

  private void SetEnum<T>(string key, T value) where T : struct, Enum {
    lock (_gate) { _store[key] = value.ToString(); }
    Persist();
    Changed?.Invoke();
  }

  private bool GetBool(string key, bool defaultValue) {
    lock (_gate)
      return _store.TryGetPropertyValue(key, out JsonNode? v) && v is JsonValue jv && jv.TryGetValue<bool>(out bool b) ? b : defaultValue;
  }

  private void SetBool(string key, bool value) {
    lock (_gate) { _store[key] = value; }
    Persist();
    Changed?.Invoke();
  }

  private double GetDouble(string key, double defaultValue) {
    lock (_gate)
      return _store.TryGetPropertyValue(key, out JsonNode? v) && v is JsonValue jv && jv.TryGetValue<double>(out double d) ? d : defaultValue;
  }

  public event Action? Changed;

  public void NotifyChanged() => Changed?.Invoke();

  private double PaneWidth(string key, double defaultValue, (double Min, double Max) range) {
    if (PreviewEnabled) return defaultValue;
    double saved = GetDouble(key, double.NaN);
    if (double.IsNaN(saved)) return defaultValue;
    return Math.Clamp(saved, range.Min, range.Max);
  }

  private void SetPaneWidth(double value, string key, (double Min, double Max) range) {
    if (PreviewEnabled) return;
    lock (_gate) { _store[key] = Math.Clamp(value, range.Min, range.Max); }
    Persist();
  }

  public double SidebarWidth {
    get => PaneWidth("sidebarWidth", 264, SidebarWidthRange);
    set => SetPaneWidth(value, "sidebarWidth", SidebarWidthRange);
  }

  public double InspectorWidth {
    get => PaneWidth("inspectorWidth", 300, InspectorWidthRange);
    set => SetPaneWidth(value, "inspectorWidth", InspectorWidthRange);
  }

  public string? KeychainError { get; private set; }

  private string _previewModel = "";

  public string ApiKey {
    get {
      if (PreviewEnabled) return "preview-key-not-a-secret";
      if (IsTestRun) return "";
      string? stored = Keychain.Get(KeySlot(Provider));
      if (!string.IsNullOrEmpty(stored)) return stored;
      return Provider == "deepseek" ? Keychain.Get("deepseek_api_key") ?? "" : "";
    }
    set {
      if (PreviewEnabled || IsTestRun) return;
      int st = Keychain.Set(KeySlot(Provider), value);
      KeychainError = st == 0 ? null : $"Keychain error {st}: the API key may not have been saved.";
    }
  }

  public string BaseURL {
    get => PreviewEnabled ? "https://preview.harness.invalid/v1"
        : IsTestRun ? "https://api.deepseek.com"
        : Get("baseURL", ProviderPreset.DefaultBaseURL);
    set => Set("baseURL", value);
  }

  public string Provider {
    get => Get("provider", "deepseek");
    set {
      Set("provider", value);
      if (ProviderPreset.For(value) is { } preset) BaseURL = preset.BaseURL;
    }
  }

  public static string KeySlot(string provider) => $"api_key.{provider}";

  public string DictationModel {
    get => Get("dictationModel", "turbo");
    set => Set("dictationModel", value);
  }

  public string Model {
    get => PreviewEnabled ? _previewModel : Get("model", "");
    set {
      if (PreviewEnabled) { _previewModel = value; return; }
      Set("model", value);
    }
  }

  public string AgentProfile {
    get {
      string v = Get("agentProfile", "standard");
      return AgentProfiles.All.Any(p => p.Id == v) ? v : "standard";
    }
    set => Set("agentProfile", value);
  }

  public Autonomy Autonomy {
    get => GetEnum("autonomy", Autonomy.AutoRead);
    set => SetEnum("autonomy", value);
  }

  public SandboxMode SandboxMode {
    get => GetEnum("sandboxMode", SandboxMode.WorkspaceWrite);
    set => SetEnum("sandboxMode", value);
  }

  public bool SandboxNetwork {
    get => GetBool("sandboxNetwork", true);
    set => SetBool("sandboxNetwork", value);
  }

  public bool SandboxProtectSecrets {
    get => GetBool("sandboxProtectSecrets", true);
    set => SetBool("sandboxProtectSecrets", value);
  }

  public string Workspace {
    get {
      if (PreviewEnabled || IsTestRun) return Directory.GetCurrentDirectory();
      string saved = Get("workspace", "");
      if (!string.IsNullOrEmpty(saved)) return saved;
      string def = DefaultWorkspacePath;
      try { Directory.CreateDirectory(def); } catch { }
      return def;
    }
    set => Set("workspace", value);
  }

  public string Appearance {
    get => Get("appearance", "System");
    set => Set("appearance", value);
  }

}
