using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json.Nodes;

namespace Dsh;

public static class Preview {
  public static bool Enabled { get; } = Environment.GetCommandLineArgs().Contains("--preview");

  public static readonly PreviewHandler Handler = new();

  public static void Seed() {
    string[] titles = new[] { "Research notes for the launch", "A cleaner project structure", "Weekly report, without the busywork" };
    foreach (string? title in titles.Reverse()) {
      Session session = SessionStore.Shared.NewSession(Settings.Shared.Workspace);
      session.Title = title;
      SessionStore.Shared.Touch(session);
    }
    Session conversation = SessionStore.Shared.NewSession(Settings.Shared.Workspace);
    conversation.Title = "Make the model picker future-proof";
    conversation.Model = "fixture/fast";
    conversation.Changes = new List<FileChange> {
      new(path: Settings.Shared.Workspace + "/src/Dsh.Core/ModelCatalog.cs",
      before: "var models = new[] { \"deepseek-chat\", \"deepseek-reasoner\" };\n",
      after: "var models = await client.Models();\n", turn: 1),
    };
    conversation.Messages = new List<Message> {
      new() { Role = Role.User, Content = "Fetch models from the API instead of keeping a hardcoded list. Keep the selection when possible." },
      new() {
        Role = Role.Assistant,
        Content = "I'll trace the model selection from the composer through to the request, then replace the static list.",
        Steps = new List<Step> {
          new() { Name = "read", Payload = "{\"file_path\":\"src/Dsh.Core/DeepSeekClient.cs\"}", Result = "Read 164 lines", Status = StepStatus.Ok, DurationMS = 12 },
          new() { Name = "read", Payload = "{\"file_path\":\"src/Dsh.Web/wwwroot/js/app.js\"}", Result = "Read 203 lines", Status = StepStatus.Ok, DurationMS = 8 },
          new() { Name = "edit", Payload = """
              {"file_path":"src/Dsh.Core/ModelCatalog.cs","old_string":"var models = new[] { \"deepseek-chat\", \"deepseek-reasoner\" };","new_string":"var models = await client.Models();"}
              """,
            Result = "edited src/Dsh.Core/ModelCatalog.cs (1 replacement)", Status = StepStatus.Ok, DurationMS = 340 },
        },
      },
      new() {
        Role = Role.Assistant,
        Content = """
        The model picker now stays in sync with the API.

        - **Discovered, not hardcoded.** Models come from `GET /models`.
        - **Selection is preserved** if the model is still available.
        - **Nothing fails silently.** Loading and connection errors appear inline.

        ```csharp
        var models = await client.Models();
        picker.setModels(models, preferred: session.model)
        ```

        The selected model is passed directly into the next request. No alias or fallback list in between.
        """,
      },
      new() { Role = Role.User, Content = "Also mark which models support tool calls.", Turn = 2 },
      new() {
        Role = Role.Assistant,
        Turn = 2,
        Content = """
        Done. Models that support tool calls now show a small wrench badge in the picker. **Check `supportsTools` first**, then:

        | Model | Tool calls | Context |
        |:------|:----------:|--------:|
        | `deepseek-chat` | yes | 128k |
        | `deepseek-reasoner` | *no* | 128k |
        """,
      },
    };
    foreach (Message m in conversation.Messages) {
      switch (m.Role) {
        case Role.User:
          conversation.Wire.Add(new WireMessage { Role = Role.User, Content = m.Content });
          break;
        case Role.Assistant:
          conversation.Wire.Add(new WireMessage { Role = Role.Assistant, Content = m.Content });
          break;
      }
    }
    SessionStore.Shared.Touch(conversation);
    if (!Environment.GetCommandLineArgs().Contains("--conversation")) {
      _ = SessionStore.Shared.NewSession(Settings.Shared.Workspace);
    }
  }

  public sealed class PreviewHandler : HttpMessageHandler {
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) {
      if (request.RequestUri?.AbsolutePath.EndsWith("/models", StringComparison.Ordinal) == true) {
        const string json = "{\"data\":[{\"id\":\"fixture/fast\"},{\"id\":\"fixture/reasoning\"}]}";
        return Task.FromResult(Respond(json, "application/json", request));
      }
      const string text = "The connection is working. This is a local UI test response, not a request to DeepSeek.\n\nYour message and selected model reached the streaming client successfully.";
      JsonObject chunk = new JsonObject {
        ["choices"] = new JsonArray(new JsonObject {
          ["delta"] = new JsonObject { ["content"] = text },
        }),
      };
      return Task.FromResult(Respond($"data: {Json.Compact(chunk)}\n\ndata: [DONE]\n\n", "text/event-stream", request));
    }

    private static HttpResponseMessage Respond(string s, string type, HttpRequestMessage request) {
      HttpResponseMessage resp = new HttpResponseMessage(HttpStatusCode.OK) { RequestMessage = request };
      ByteArrayContent content = new ByteArrayContent(Encoding.UTF8.GetBytes(s));
      content.Headers.ContentType = new MediaTypeHeaderValue(type);
      resp.Content = content;
      return resp;
    }
  }
}
