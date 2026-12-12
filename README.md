# dsh-proper (.NET)

A .NET version of [deepseek-harness-proper](https://github.com/Sinhran/deepseek-harness-proper),
a chat app for the DeepSeek API agent loop. Not affiliated with DeepSeek.

## Running

    dotnet build
    dotnet run --project src/Dsh.Web

Then open the URL it prints. Needs the .NET 11 SDK.

Self-contained build:

    dotnet publish src/Dsh.Web -c Release -r linux-x64 --self-contained -o build/web

Other RIDs: `osx-arm64`, `osx-x64`, `win-x64`, `win-arm64`.

## Projects

- `src/Dsh.Core` has the agent loop, tools, plugins, storage and settings.
- `src/Dsh.Web` is the ASP.NET Core / Razor Pages front end.
- `src/Dsh.Core/Resources/AgentProfiles` has the agent presets. Run
  `python3 scripts/vendor-agent-profiles.py` to regenerate `AgentProfileYAML.cs`.

## Notes

The agent can read and write files in the folder you pick, and can run shell
commands if you allow it. Sessions are stored locally in SQLite. The database is automatically created on startup.

Alternative SQL Server implementation is also available. It is excluded from the build. The API key is stored in macOS keychain.

## Credits

- [DeepSeek Harness](https://github.com/deepseek-ai/deepseek-harness) (MIT, DeepSeek):
  agent presets and whale artwork.
- [Lucide](https://github.com/lucide-icons/lucide) (ISC): icons.
- DuckDuckGo is used for the `web_search` tool.

See [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md) for the full licenses.

## License

Apache License 2.0, see [LICENSE](LICENSE) and [NOTICE](NOTICE).
