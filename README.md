# Claude Desktop Usage für BullDeck

*[English version](README.en.md)*

Ein Plugin im **Stream-Deck-Plugin-Format** für [BullDeck](https://github.com/bullworks-at/bulldeck). Es zeigt auf einer Taste, wie viel du von deinem Claude-Kontingent verbraucht hast, und wann es zurückgesetzt wird. Das sind dieselben Werte wie in Claude Desktop unter **Einstellungen → Nutzung**.

| Was | Anzeige |
|---|---|
| **Fenster** (oben) | „Sitzung“ (5-Stunden-Fenster), „Woche“ (alle Modelle) oder „Woche Sonnet“ / „Woche Opus“, bzw. der Anzeigetext der Taste |
| **Nutzung** (Mitte) | Prozent mit Balken: blau, ab 80 % orange, ab 100 % rot |
| **Rücksetzung** (unten) | Zeit bis zur nächsten Rücksetzung, z. B. „↻ 2:14 h“, „↻ 42 min“ oder „↻ 3 T 4 h“ |

**Beim Drücken** (einstellbar): zwischen Sitzung und Woche umschalten, nur neu abfragen oder die Nutzungsseite von Claude öffnen. Jeder Druck fragt außerdem sofort neu ab (höchstens alle 20 Sekunden).

## Voraussetzung: Claude Code

Die Werte kommen über die Anmeldung von **Claude Code** auf diesem PC. Claude Code muss installiert und einmal angemeldet sein (`claude`, dann `/login`). Weder Claude Code noch Claude Desktop müssen laufen.

- Das Plugin liest die Anmeldung aus `%USERPROFILE%\.claude\.credentials.json` (bzw. `%CLAUDE_CONFIG_DIR%`). Es **liest nur** und verändert nichts.
- Der Zugang gilt jeweils einige Stunden, Claude Code erneuert ihn selbst. Ist er abgelaufen, zeigt die Taste **„Claude Code öffnen“**. Sobald Claude Code kurz lief, geht es von selbst weiter.
- Der Zugangsschlüssel wird nur an Anthropic geschickt (`api.anthropic.com`) und nie protokolliert.

## Gut zu wissen

- Abgefragt wird jede Minute. Die Restzeit auf der Taste läuft dazwischen weiter.
- Schlägt eine Abfrage fehl (z. B. offline), bleiben die letzten Werte bis zu 30 Minuten stehen; danach zeigt die Taste „offline“ bzw. „Fehler“.
- Die Abfrage ist dieselbe, die Claude Code für `/usage` verwendet. Sie ist **nicht offiziell dokumentiert**. Ändert Anthropic sie, zeigt die Taste einen Fehler, bis das Plugin angepasst ist.
- Da es das übliche Stream-Deck-Plugin-Protokoll verwendet, sollte es auch in OpenDeck und der Stream-Deck-App laufen. Getestet ist es bisher nur mit BullDeck.
- Protokoll: `%LOCALAPPDATA%\bullworks-at\ClaudeDesktopUsage\claude-desktop-usage.log`
- Diagnose: `ClaudeDesktopUsage.exe status` fragt einmal ab und zeigt alle Fenster mit Prozent und Restzeit.

## Bauen und installieren

- **Mit BullDeck:** Liegt dieses Repository neben `bulldeck` (z. B. `E:\bullworks-at\BullDeck-Projekte\BullDeck-claude-desktop-usage`), baut `build.bat` von BullDeck es gleich mit.
- **Als Paket:** `pack.ps1` erzeugt `out\ClaudeDesktopUsage-<Version>.streamDeckPlugin`, das sich in BullDeck über „Plugins verwalten …“ importieren lässt.
- **Tests:** `test.bat`

| Datei | Aufgabe |
|---|---|
| `src/Credentials.cs` | liest die Anmeldung von Claude Code |
| `src/Usage.cs` | Abfrage bei Anthropic und Auswertung der Antwort |
| `src/UsageMonitor.cs` | wann abgefragt wird, Fehler und abgelaufene Anmeldung |
| `src/UsageView.cs` | was die Taste zeigt (Text, Farbe, Restzeit) |
| `src/KeyImages.cs` | Tastenbild als SVG |
| `src/ClaudeDesktopUsagePlugin.cs` | Verbindung zu BullDeck (Stream-Deck-Protokoll) |
| `sdPlugin/` | Manifest, Einstellungsseite, Bilder |

## Lizenz

PolyForm Strict 1.0.0 – siehe [LICENSE](LICENSE), © 2026 bullworks-at. Nutzung für nicht-kommerzielle Zwecke erlaubt; Verändern und Weitergeben nicht. „Claude“ ist eine Marke von Anthropic. Dieses Plugin ist ein unabhängiges Projekt und steht in keiner Verbindung zu Anthropic.
