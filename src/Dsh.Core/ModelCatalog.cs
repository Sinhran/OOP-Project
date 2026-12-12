namespace Dsh;

public abstract record State {
  public sealed record Disconnected() : State;
  public sealed record Loading() : State;
  public sealed record Ready() : State;
  public sealed record Failed(string Error) : State;
}

public sealed class ModelCatalog {
  public const string SettingsChangedNotification = "HarnessSettingsChanged";
  public const string ModelsChangedNotification = "HarnessModelsChanged";

  public static readonly ModelCatalog Shared = new();

  public State State { get; private set; } = new State.Disconnected();

  public List<string> Models { get; private set; } = new();

  private CancellationTokenSource? _refreshCts;
  private readonly object _gate = new();

  public event Action? ModelsChanged;

  public static string PreferredModel(IReadOnlyList<string> models, string settingsDefault, string sessionModel) {
    if (models.Contains(sessionModel)) return sessionModel;
    if (models.Contains(settingsDefault)) return settingsDefault;
    return models.Count > 0 ? models[0] : sessionModel;
  }

  public void Refresh() {
    _refreshCts?.Cancel();
    _refreshCts?.Dispose();
    CancellationTokenSource cts = new CancellationTokenSource();
    _refreshCts = cts;
    CancellationToken ct = cts.Token;
    lock (_gate) { Models = new List<string>(); }
    if (Settings.Shared.ApiKey.Length == 0) {
      lock (_gate) { State = new State.Disconnected(); }
      Notify();
      return;
    }
    lock (_gate) { State = new State.Loading(); }
    Notify();
    DeepSeekClient client = new DeepSeekClient();
    client.Config = new Config { BaseURL = Settings.Shared.BaseURL, ApiKey = Settings.Shared.ApiKey };
    _ = Task.Run(async () => {
      try {
        List<string> fetched = await client.Models(ct).ConfigureAwait(false);
        if (ct.IsCancellationRequested) return;
        lock (_gate) {
          Models = fetched;
          State = new State.Ready();
        }
      } catch (Exception e) {
        if (ct.IsCancellationRequested) return;
        lock (_gate) { State = new State.Failed(e.Message); }
      }
      Notify();
    }, ct);
  }

  private void Notify() => ModelsChanged?.Invoke();
}
