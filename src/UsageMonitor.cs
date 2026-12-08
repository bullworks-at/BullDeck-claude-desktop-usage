namespace ClaudeDesktopUsage;

public enum MonitorState
{
    /// <summary>Noch nicht abgefragt.</summary>
    Unknown,
    /// <summary>Keine Anmeldung von Claude Code gefunden.</summary>
    NotLoggedIn,
    /// <summary>Zugang abgelaufen – Claude Code erneuert ihn beim nächsten Start.</summary>
    Expired,
    /// <summary>Anmeldung ohne das Recht, die Nutzung zu lesen.</summary>
    NoScope,
    /// <summary>Daten vorhanden (ggf. etwas älter, siehe <see cref="UsageMonitor.Stale"/>).</summary>
    Ok,
    /// <summary>Abfrage fehlgeschlagen und keine (aktuellen) Daten.</summary>
    Error,
}

/// <summary>
/// Hält den letzten Stand der Nutzung und entscheidet, wann neu abgefragt wird.
/// Die Anmeldung wird bei jeder Abfrage neu gelesen (Claude Code erneuert sie selbst) und nie verändert.
/// </summary>
public sealed class UsageMonitor(IUsageSource source, Func<CredentialResult> readCredentials, Func<DateTimeOffset> now)
{
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(60);
    public static readonly TimeSpan ErrorDelay = TimeSpan.FromMinutes(2);
    public static readonly TimeSpan RateLimitDelay = TimeSpan.FromMinutes(5);
    /// <summary>Abgelaufene Anmeldung öfter prüfen, damit es nach dem Öffnen von Claude Code gleich weitergeht.</summary>
    public static readonly TimeSpan ExpiredRecheck = TimeSpan.FromSeconds(20);
    /// <summary>Tastendruck fragt sofort ab – aber höchstens so oft.</summary>
    public static readonly TimeSpan MinForcedGap = TimeSpan.FromSeconds(20);
    /// <summary>Älter als das gelten Daten nach Fehlern nicht mehr als brauchbar.</summary>
    public static readonly TimeSpan MaxStale = TimeSpan.FromMinutes(30);

    readonly SemaphoreSlim _gate = new(1, 1);
    DateTimeOffset _next = DateTimeOffset.MinValue;
    DateTimeOffset _lastAttempt = DateTimeOffset.MinValue;

    public MonitorState State { get; private set; } = MonitorState.Unknown;
    public UsageData? Data { get; private set; }
    public DateTimeOffset? LastSuccess { get; private set; }
    /// <summary>Daten werden angezeigt, die letzte Abfrage ist aber fehlgeschlagen.</summary>
    public bool Stale { get; private set; }
    public string Detail { get; private set; } = "";
    public string Plan { get; private set; } = "";
    public string CredentialPath { get; private set; } = "";

    public bool Due => now() >= _next;

    /// <summary>Abfragen, wenn fällig (oder bei <paramref name="force"/> sofort, aber nicht öfter als alle 20 s). true = etwas hat sich geändert.</summary>
    public async Task<bool> RefreshAsync(bool force = false, CancellationToken ct = default)
    {
        var t = now();
        if (force ? t - _lastAttempt < MinForcedGap : t < _next) return false;
        if (!await _gate.WaitAsync(0, ct)) return false;   // läuft schon
        try
        {
            _lastAttempt = t;
            var before = (State, Stale, Detail, Data);
            await RefreshCore(t, ct);
            return before != (State, Stale, Detail, Data);
        }
        finally { _gate.Release(); }
    }

    async Task RefreshCore(DateTimeOffset t, CancellationToken ct)
    {
        var cred = readCredentials();
        CredentialPath = cred.Path;
        switch (cred.Status)
        {
            case CredentialStatus.Missing:
                Set(MonitorState.NotLoggedIn, "keine Anmeldung von Claude Code gefunden", Interval, t, clear: true);
                return;
            case CredentialStatus.Invalid:
                Set(MonitorState.Error, "Anmeldedatei von Claude Code nicht lesbar", ErrorDelay, t, clear: true);
                return;
        }
        var token = cred.Token!;
        Plan = token.Plan;
        if (!token.HasProfileScope) { Set(MonitorState.NoScope, "Anmeldung ohne Recht „user:profile“", Interval, t, clear: true); return; }
        if (token.IsExpired(t)) { Set(MonitorState.Expired, "Anmeldung abgelaufen", ExpiredRecheck, t, clear: false); return; }

        var r = await source.FetchAsync(token.AccessToken, ct);
        switch (r.Status)
        {
            case FetchStatus.Ok:
                Data = r.Data; LastSuccess = t; Stale = false; Detail = ""; State = MonitorState.Ok;
                _next = t + Interval;
                return;
            case FetchStatus.Unauthorized:
                Set(MonitorState.Expired, "Anmeldung nicht mehr gültig", ExpiredRecheck, t, clear: false);
                return;
            case FetchStatus.RateLimited:
                Failed("zu viele Abfragen – kurze Pause", RateLimitDelay, t);
                return;
            default:
                Failed(r.Status == FetchStatus.Offline ? "offline" : "Abfrage fehlgeschlagen" + (r.Detail.Length > 0 ? $" ({r.Detail})" : ""), ErrorDelay, t);
                return;
        }
    }

    /// <summary>Fehler bei der Abfrage: vorhandene Daten weiter zeigen (als „veraltet“), solange sie nicht zu alt sind.</summary>
    void Failed(string detail, TimeSpan delay, DateTimeOffset t)
    {
        Detail = detail;
        _next = t + delay;
        if (Data != null && LastSuccess is { } ls && t - ls <= MaxStale) { State = MonitorState.Ok; Stale = true; }
        else { State = MonitorState.Error; Stale = false; Data = null; }
    }

    void Set(MonitorState s, string detail, TimeSpan delay, DateTimeOffset t, bool clear)
    {
        State = s; Detail = detail; Stale = false; _next = t + delay;
        if (clear) Data = null;
    }

    /// <summary>Text für die Einstellungsseite (ohne Zugangsschlüssel).</summary>
    public string StatusText()
    {
        string plan = Plan.Length > 0 ? $" ({char.ToUpperInvariant(Plan[0])}{Plan[1..]})" : "";
        string last = LastSuccess is { } ls ? $" Zuletzt abgefragt: {ls.ToLocalTime():HH:mm:ss}." : "";
        return State switch
        {
            MonitorState.Unknown => "Wird abgefragt …",
            MonitorState.NotLoggedIn => $"Keine Anmeldung von Claude Code gefunden ({CredentialPath}). Bitte Claude Code installieren und einmal anmelden.",
            MonitorState.Expired => "Die Anmeldung von Claude Code ist abgelaufen. Claude Code kurz öffnen – danach geht es von selbst weiter." + last,
            MonitorState.NoScope => "Die Anmeldung von Claude Code darf die Nutzung nicht lesen. In Claude Code mit /login neu anmelden.",
            MonitorState.Error => $"Fehler: {Detail}.",
            _ => $"Angemeldet über Claude Code{plan}.{last}" + (Stale ? $" Letzte Abfrage: {Detail}." : ""),
        };
    }
}
