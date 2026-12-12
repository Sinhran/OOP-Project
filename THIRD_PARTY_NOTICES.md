# Third-party notices

dsh-proper (Proper) — a native macOS chat front end for the DeepSeek API agent
loop — is licensed under the Apache License 2.0 (see LICENSE and NOTICE).
Some parts come from other projects:

## DeepSeek Harness

- Repository: https://github.com/deepseek-ai/deepseek-harness
- Copyright (c) 2026 DeepSeek
- License: MIT

Material used here:

- The four agent presets (`src/Dsh.Core/Resources/AgentProfiles/*.patch.yml`)
  are vendored as is. Regenerate the embedded fallback with
  `python3 scripts/vendor-agent-profiles.py`.
- The whale ("fish") artwork, from
  `packages/client/ui-primitives/src/FishLogo.tsx`, is reproduced as vector path
  data as `FISH_PATH` in `src/Dsh.Web/wwwroot/js/app.js`.
- Tool-step titles, result pruning, and conversation branching follow its
  design.

The whale artwork is DeepSeek's brand asset. The MIT license covers copyright
only, not trademark. "DeepSeek" and "DeepSeek Harness" are trademarks of their
rights holders and are used here only to describe what this app works with.
The license grants no rights to use those trademarks. dsh-proper is unofficial
and is not affiliated with, endorsed by, or sponsored by DeepSeek.

The MIT license text, reproduced in full as it requires:

    MIT License

    Copyright (c) 2026 DeepSeek

    Permission is hereby granted, free of charge, to any person obtaining a copy
    of this software and associated documentation files (the "Software"), to
    deal in the Software without restriction, including without limitation the
    rights to use, copy, modify, merge, publish, distribute, sublicense, and/or
    sell copies of the Software, and to permit persons to whom the Software is
    furnished to do so, subject to the following conditions:

    The above copyright notice and this permission notice shall be included in
    all copies or substantial portions of the Software.

    THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
    AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING
    FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS
    IN THE SOFTWARE.

## DeepSeek Harness (Proper)

- Repository: https://github.com/Sinhran/deepseek-harness-proper
- License: Apache License 2.0 (see LICENSE and NOTICE)

The Swift implementation of the same app is the behavioral and visual
reference for this port; UI copy, metrics, and phrasing follow it.

## DuckDuckGo

The `web_search` tool reads DuckDuckGo's HTML results page. Not affiliated with
Duck Duck Go, Inc.

## SF Symbols

No Apple symbol artwork is used or redistributed. The web UI does not use SF
Symbols: their license permits them "solely for creating user interfaces to be
used in software products running on Apple's iOS, iPadOS, macOS, tvOS or
watchOS operating systems," and serving those glyphs from a web server would
distribute them outside that scope. The UI therefore uses a different icon set
(see Lucide below) chosen to read the same at a glance.

SF Symbols also may not be used in app icons, logos, or other trademark use,
nor may glyphs confusingly similar to them.

## Whisper (dictation)

Dictation uses OpenAI's Whisper model through whisper.cpp, via the Whisper.net
bindings. All three layers are MIT licensed, and the model files are MIT as
well, so nothing here restricts redistribution.

- **Whisper.net** — https://github.com/sandrohanea/whisper.net, MIT.
- **whisper.cpp** — https://github.com/ggml-org/whisper.cpp, MIT,
  © 2023-2026 The ggml authors.
- **Whisper model weights** — https://github.com/openai/whisper, MIT,
  © 2022 OpenAI. Converted to GGML format by whisper.cpp; files are fetched
  from the whisper.cpp mirror on Hugging Face.

Whisper.net ships the whisper.cpp and ggml natives for osx-arm64/x64,
linux-arm64/x64, and win-arm64/x64, so inference needs no external install on
any of those platforms.

The app does not bundle model weights. It downloads the selected model once on
first use into the user's application-data directory; transcription then runs
locally and audio is never sent anywhere.

Audio decoding is entirely managed. The browser captures raw samples and
resamples them to 16 kHz mono PCM WAV with Web Audio, and the server parses
that WAV directly, so dictation has no ffmpeg or libav dependency and no
copyleft obligation attached to audio handling.

## Lucide

- Repository: https://github.com/lucide-icons/lucide
- License: ISC (permissive; requires the copyright notice be retained)
- Copyright (c) 2026 Lucide Icons and Contributors

The web interface's icon set (`src/Dsh.Web/wwwroot/icons/*.svg`) is derived
from Lucide and rewritten as single-color masks that inherit `currentColor`.
The ISC permission notice is reproduced below, as that license requires:

    Permission to use, copy, modify, and/or distribute this software for any
    purpose with or without fee is hereby granted, provided that the above
    copyright notice and this permission notice appear in all copies.

    THE SOFTWARE IS PROVIDED "AS IS" AND THE AUTHOR DISCLAIMS ALL WARRANTIES
    WITH REGARD TO THIS SOFTWARE INCLUDING ALL IMPLIED WARRANTIES OF
    MERCHANTABILITY AND FITNESS. IN NO EVENT SHALL THE AUTHOR BE LIABLE FOR
    ANY SPECIAL, DIRECT, INDIRECT, OR CONSEQUENTIAL DAMAGES OR ANY DAMAGES
    WHATSOEVER RESULTING FROM LOSS OF USE, DATA OR PROFITS, WHETHER IN AN
    ACTION OF CONTRACT, NEGLIGENCE OR OTHER TORTIOUS ACTION, ARISING OUT OF
    OR IN CONNECTION WITH THE USE OR PERFORMANCE OF THIS SOFTWARE.

## NuGet packages

The core library depends on AngleSharp (MIT), Jint (BSD-2-Clause), and PdfPig
(Apache 2.0); the tests use xUnit (Apache 2.0). Each package ships under its
own license in the package feed.
