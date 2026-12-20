# Claude Desktop Usage (BullDeck-Plugin)

Zeigt die Claude-Nutzung (Sitzung = 5-Stunden-Fenster, Woche, Woche Sonnet/Opus) in Prozent mit Balken und die Zeit bis zur Rücksetzung.
Kennung `com.github.bullworks-at.claudedesktopusage`. Allgemeine Regeln: siehe `..\..\CLAUDE.md`.

## Datenquelle

- Liest die Anmeldung von **Claude Code**: `%USERPROFILE%\.claude\.credentials.json` (bzw. `%CLAUDE_CONFIG_DIR%`), Abschnitt `claudeAiOauth` (`accessToken`, `expiresAt` in ms, `scopes`, `subscriptionType`). **Nur lesen, nie schreiben**, Token nie protokollieren.
- Abfrage: `GET https://api.anthropic.com/api/oauth/usage` mit `Authorization: Bearer …` und `anthropic-beta: oauth-2025-04-20`; Antwort `five_hour`/`seven_day`/… mit `utilization` (0–100) und `resets_at`. **Nicht offiziell dokumentiert.**
- Die Anmeldung von Claude Desktop (verschlüsselt per DPAPI) wird bewusst **nicht** verwendet.
- Abgelaufene Anmeldung → Taste „Claude Code öffnen“; das Plugin erneuert sie nicht selbst (Option für später).
- Falls `.credentials.json` trotz Anmeldung fehlt: Claude Code speichert evtl. in der Windows-Anmeldeinformationsverwaltung – dann diese als zweite Quelle einbauen.

## Aufbau

- `Credentials.cs`, `Usage.cs` (Abfrage, `IUsageSource`), `UsageMonitor.cs` (jede Minute, nach Fehler 2 min, bei 429 5 min, Tastendruck sofort aber max. alle 20 s, veraltete Daten bis 30 min), `UsageView.cs` (Text, Farbe: blau / ab 80 % orange / ab 100 % rot, Restzeit „2:14 h“), `KeyImages.cs`, `ClaudeDesktopUsagePlugin.cs`.
- Taste drücken: Sitzung ↔ Woche umschalten (Standard), neu abfragen oder Nutzungsseite öffnen.
- Tests: `tests/ClaudeDesktopUsage.Tests` (`test.bat`). Diagnose: `ClaudeDesktopUsage.exe status`. Protokoll: `%LOCALAPPDATA%\bullworks-at\ClaudeDesktopUsage\claude-desktop-usage.log`.
- Hochladen und Release: `push.bat` eine Ebene höher in `BullDeck-Projekte` (für alle Repos gemeinsam; Beschreibung in `BullDeck\CLAUDE.md`). Im Repo selbst gibt es keine `push.bat`.
