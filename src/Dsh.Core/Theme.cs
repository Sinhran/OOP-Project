namespace Dsh;

public readonly record struct ThemeColor(uint Hex, double Alpha = 1) {
  public string HexString => $"#{Hex:X6}";
  public override string ToString() => Alpha >= 1 ? HexString : $"{HexString} @{Alpha}";
}

public readonly record struct ThemePair(ThemeColor Light, ThemeColor Dark) {
  public static ThemePair Tok(uint light, uint dark, double alpha = 1) =>
      new(new ThemeColor(light, alpha), new ThemeColor(dark, alpha));

  public static ThemePair Wash(double lightAlpha, double darkAlpha, bool darkIsWhite = true) =>
      new(new ThemeColor(0x000000, lightAlpha),
          new ThemeColor(darkIsWhite ? 0xFFFFFFu : 0x000000u, darkAlpha));

  public ThemeColor Resolve(bool darkAppearance) => darkAppearance ? Dark : Light;
}

public readonly record struct FontRole(string Family, double Size, string Weight, string? Fallback = null);

public static class T {

  public static ThemePair BgBase => ThemePair.Tok(0xF5F4F0, 0x050505);
  public static ThemePair BgLayer2 => ThemePair.Tok(0xFFFFFF, 0x161511);

  public static ThemePair SidebarFill => ThemePair.Tok(0xEFEEE9, 0x0B0A07);
  public static ThemePair NavItemActive => ThemePair.Tok(0xE4E2DA, 0x24221B);

  public static ThemePair Bubble => ThemePair.Tok(0xFFFFFF, 0x1C1B15);
  public static ThemePair InputMajor => ThemePair.Tok(0xFFFFFF, 0x161511);
  public static ThemePair Selector => ThemePair.Tok(0xF8F7F4, 0x1E1D18);

  public static ThemePair CodeBlock => ThemePair.Tok(0xF1EFEA, 0x0B0A07);
  public static ThemePair CodeBlockBanner => ThemePair.Tok(0xEAE8E2, 0x1E1D18);

  public static ThemePair LabelPrimary => ThemePair.Tok(0x16150F, 0xF7F6F2);
  public static ThemePair LabelSecondary => ThemePair.Tok(0x5B5952, 0xB9B7B0);
  public static ThemePair LabelTertiary => ThemePair.Tok(0x6B6960, 0x908E87);
  public static ThemePair LabelCaption => ThemePair.Tok(0x6E6C63, 0x85837A);
  public static ThemePair LabelPrimaryDim => ThemePair.Tok(0x16150F, 0xE9E7E0);
  public static ThemePair LabelOnPrimary => ThemePair.Tok(0xFFFFFF, 0x050505);
  public static ThemePair LabelInverted => ThemePair.Tok(0xFFFFFF, 0x353430);
  public static ThemePair LabelBluish => ThemePair.Tok(0x1D4ED8, 0x93C5FD);

  public static ThemePair BorderL1 => ThemePair.Wash(0.04, 0.05);
  public static ThemePair BorderL1c => BorderL1;
  public static ThemePair BorderL2 => ThemePair.Wash(0.08, 0.08);
  public static ThemePair BorderL3 => ThemePair.Wash(0.12, 0.12);

  public static ThemePair BrandPrimary => ThemePair.Tok(0x16150F, 0xF7F6F2);
  public static ThemePair BrandPrimaryHover => ThemePair.Tok(0x4A4945, 0xE9E7E0);
  public static ThemePair BrandBlue => ThemePair.Tok(0x2563EB, 0x60A5FA);
  public static ThemePair Accent => ThemePair.Tok(0x2563EB, 0x60A5FA);
  public static ThemePair AccentSoft => ThemePair.Tok(0xDBEAFE, 0x15344E);
  public static ThemePair AccentText => ThemePair.Tok(0x1D4ED8, 0x93C5FD);
  public static ThemePair AccentBluish => LabelBluish;

  public static ThemePair InfoFill => ThemePair.Tok(0x60A5FA, 0x3B82F6);
  public static ThemePair InfoHover => ThemePair.Tok(0x3B82F6, 0x60A5FA);
  public static ThemePair CtaFill => ThemePair.Tok(0x2563EB, 0x60A5FA);
  public static ThemePair CtaHover => ThemePair.Tok(0x1D4ED8, 0x93C5FD);

  public static ThemePair HoverBg => ThemePair.Wash(0.04, 0.05);
  public static ThemePair HoverBgSolid => ThemePair.Tok(0xEAE8E2, 0x24221B);
  public static ThemePair HoverBgDanger => new(
      new ThemeColor(0xBA2723, 0.08),
      new ThemeColor(0xF0776D, 0.15));

  public static ThemePair WarnLabel => ThemePair.Tok(0x9C4F00, 0xFFCB6B);
  public static ThemePair WarnTertiary => ThemePair.Tok(0xFDF3DA, 0x2A2210);
  public static ThemePair ErrorPrimary => ThemePair.Tok(0xBA2723, 0xF0776D);
  public static ThemePair SuccessText => ThemePair.Tok(0x237A34, 0x6FD08C);

  public static ThemePair DiffAddBg => new(
      new ThemeColor(0x229E44, 0.12),
      new ThemeColor(0x6FD08C, 0.12));
  public static ThemePair DiffDelBg => new(
      new ThemeColor(0xBA2723, 0.10),
      new ThemeColor(0xF0776D, 0.12));
  public static ThemePair DiffAddText => ThemePair.Tok(0x237A34, 0x6FD08C);
  public static ThemePair DiffDelText => ThemePair.Tok(0xBA2723, 0xF0776D);

  public static ThemePair Text => LabelPrimary;
  public static ThemePair Secondary => LabelSecondary;
  public static ThemePair ContentBg => BgBase;
  public static ThemePair CodeBg => CodeBlock;

  public static FontRole Ui(double size = 14, string weight = "regular") => new("System", size, weight);

  public static FontRole Serif(double size = 26, string weight = "regular") => new("New York", size, weight, "Georgia");

  public static FontRole Mono(double size = 11, string weight = "regular") => new("SF Mono", size, weight);

  public static string ToolIcon(string name) => name switch {
    "read" => "doc.text",
    "write" => "square.and.pencil",
    "edit" => "pencil.line",
    "bash" => "terminal",
    "grep" => "magnifyingglass",
    "glob" => "folder",
    "web_fetch" or "web_search" => "globe",
    "schedule_create" or "schedule_list" or "schedule_delete" => "clock",
    "subagent" => "person.2",
    "plugin_manager" => "puzzlepiece.extension",
    _ => "wrench.and.screwdriver",
  };
}
