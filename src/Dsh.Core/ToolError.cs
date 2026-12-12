namespace Dsh;

public class ToolError : Exception {
  public enum Kind { Missing, Denied, Failed }

  public Kind ErrorKind { get; }
  public string? Param { get; }

  private ToolError(Kind kind, string? param, string message) : base(message) {
    ErrorKind = kind; Param = param;
  }

  public static ToolError Missing(string param) => new(Kind.Missing, param, $"missing required parameter: {param}");
  public static ToolError Denied => new(Kind.Denied, null, "denied by user");
  public static ToolError Failed(string message) => new(Kind.Failed, null, message);

  public static ToolError FromError(Exception e) => e is ToolError te ? te : Failed(e.Message);
}
