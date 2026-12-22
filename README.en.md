# Claude Desktop Usage for BullDeck

*[Deutsche Version](README.md)*

A plugin in the **Stream Deck plugin format** for [BullDeck](https://github.com/bullworks-at/bulldeck). It shows on a key how much of your Claude usage limit you have used and when it resets. These are the same values as in Claude Desktop under **Settings → Usage**.

**Windows only** (10/11).

| What | Display |
|---|---|
| **Window** (top) | "Jetzt" (now: current session, 5-hour window), "Woche" (week, all models) or "Woche Sonnet" / "Woche Opus", or the key title |
| **Reset** (bottom) | instead of the percentage, the time until the next reset, e.g. "2:14 h", "42 min" or "3 T 4 h" (days, hours) |
| **Usage** (bottom) | the bar shows the percentage: blue, orange from 80 %, red from 100 % |

**On key press** (configurable): toggle between session and week, just refresh, or open Claude's usage page. Every press also refreshes immediately (at most every 20 seconds).

## Requirement: Claude Code

The values come from the **Claude Code** login on this PC. Claude Code must be installed and signed in once (`claude`, then `/login`). Neither Claude Code nor Claude Desktop needs to be running.

- The plugin reads the login from `%USERPROFILE%\.claude\.credentials.json` (or `%CLAUDE_CONFIG_DIR%`). It **only reads** and never changes anything.
- The access token is valid for a few hours; Claude Code renews it itself. When it has expired, the key shows **"Claude Code öffnen"** (open Claude Code). As soon as Claude Code has run briefly, it continues on its own.
- The token is only sent to Anthropic (`api.anthropic.com`) and is never logged.

## Good to know

- Usage is fetched once a minute; the remaining time on the key keeps counting in between.
- If a request fails (e.g. offline), the last values stay for up to 30 minutes; after that the key shows "offline" or "Fehler" (error).
- The request is the same one Claude Code uses for `/usage`. It is **not officially documented**. If Anthropic changes it, the key shows an error until the plugin is updated.
- Since it uses the standard Stream Deck plugin protocol, it should also work in OpenDeck and the Stream Deck app. So far it has only been tested with BullDeck.
- Log: `%LOCALAPPDATA%\bullworks-at\ClaudeDesktopUsage\claude-desktop-usage.log`
- Diagnostics: `ClaudeDesktopUsage.exe status` fetches once and lists all windows with percentage and remaining time.

## Install

- **With the BullDeck setup:** run [BullDeck-Setup.exe](https://github.com/bullworks-at/bulldeck/releases/latest/download/BullDeck-Setup.exe) and tick "Claude Desktop Usage" in the plugin list. If BullDeck is already installed, just run the setup again; it also updates the plugins.
- **By hand:** download `ClaudeDesktopUsage-<version>.streamDeckPlugin` from the [releases](https://github.com/bullworks-at/BullDeck-claude-desktop-usage/releases) and drop it onto the BullDeck window. With the Stream Deck app installed, double-click it.

Requirements: Windows 10/11, .NET 10 runtime or newer (included by the BullDeck setup), plus Claude Code (see above).

## Build and test

```
dotnet publish ClaudeDesktopUsage.csproj -c Release -o out/com.github.bullworks-at.claudedesktopusage.sdPlugin
dotnet test tests/ClaudeDesktopUsage.Tests/ClaudeDesktopUsage.Tests.csproj
```

- `pack.ps1` builds and packs the plugin as a `.streamDeckPlugin`, `test.bat` runs the tests.
- If this repository sits next to BullDeck (`..\BullDeck-claude-desktop-usage`), BullDeck's `build.bat` builds the plugin as well.
- For every published release GitHub runs the tests and attaches the package.

## Privacy

The plugin **collects no data**, contains no statistics or telemetry and sends **nothing to me** (the developer, bullworks-at) or to other web services. Its only connection is the usage query at Anthropic (`api.anthropic.com`) with your own Claude Code login – which is the plugin's purpose. The login is only read and never logged.

## License

PolyForm Strict 1.0.0 – see [LICENSE](LICENSE), © 2026 bullworks-at. Noncommercial use is permitted; modifying and redistributing are not. "Claude" is a trademark of Anthropic. This plugin is an independent project and is not affiliated with Anthropic.
