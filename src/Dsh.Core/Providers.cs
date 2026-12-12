namespace Dsh;

public sealed record ProviderPreset(string Id, string Name, string BaseURL, string DefaultModel, string KeyHint) {
  public const string DefaultBaseURL = "https://api.deepseek.com";

  public static readonly IReadOnlyList<ProviderPreset> All = new[] {
    new ProviderPreset("deepseek", "DeepSeek", "https://api.deepseek.com",
    "deepseek-chat", "sk-…"),
    new ProviderPreset("mistral", "Mistral", "https://api.mistral.ai/v1",
    "mistral-large-latest", "mstrl_…"),
    new ProviderPreset("custom", "Custom", "",
    "", "your key"),
  };

  public static ProviderPreset? For(string id) =>
      All.FirstOrDefault(p => p.Id == id);

  public static string NameOf(string id) => For(id)?.Name ?? id;

  public static string BaseURLFor(string id, string stored) =>
      For(id) is { BaseURL.Length: > 0 } p ? p.BaseURL : stored;
}
