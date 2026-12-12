using System.Globalization;
using System.Text;

namespace Dsh;

public static class SessionPrompt {
  public static void SystemPromptInit(this Session s) => s.SystemPromptInit(Settings.Shared.Model);

  public static void SystemPromptInit(this Session s, string model) {
    string ws = s.Workspace;
    Profile profile = AgentProfiles.Profile(Settings.Shared.AgentProfile);
    string persona = profile.PersonaPrefix.Replace("{{model}}", model.Length == 0 ? "unknown model" : model);
    if (profile.PersonaComplete) {
      s.Wire = new List<WireMessage> { new() { Role = Role.System, Content = persona } };
      return;
    }
    string skills = PluginEngine.Shared.SkillBlocks();
    if (profile.InstructionsMaxBytes is { } cap) {
      byte[] bytes = Encoding.UTF8.GetBytes(skills);
      if (bytes.Length > cap)
        skills = Encoding.UTF8.GetString(bytes, 0, cap);
    }
    List<string> lines = new List<string> { persona, "", $"Workspace: {ws}" };
    if (profile.HasTimeContext) {
      lines.Add("");
      lines.Add($"Current time: {MediumDateShortTime(DateTime.Now)}");
    }
    lines.Add("");
    lines.Add($"Capabilities: {AgentProfiles.CapabilitySummary(profile)}.");
    lines.Add("File changes you make appear in the user's Review pane automatically.");
    lines.Add("");
    lines.Add("Guidelines:");
    lines.Add("- Prefer tools over prose. Verify claims by running commands.");
    lines.Add("- Keep answers tight. When you modify code, run the build/tests.");
    if (skills.Length > 0) { lines.Add(""); lines.Add(skills); }
    s.Wire = new List<WireMessage> { new() { Role = Role.System, Content = string.Join("\n", lines) } };
  }

  private static string MediumDateShortTime(DateTime d) =>
      d.ToString("MMM d, yyyy 'at' h:mm tt", CultureInfo.CurrentCulture);
}
