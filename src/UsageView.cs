using System.Globalization;
using System.Text.Json.Nodes;

namespace ClaudeDesktopUsage;

/// <summary>Einstellungen einer Taste.</summary>
public sealed record KeySettings(string Window, string Press)
{
    /// <summary>Anzeigetext der Taste aus BullDeck bzw. Stream Deck (titleParametersDidChange); leer = keiner.</summary>
    public string Title { get; init; } = "";

    public static KeySettings Parse(JsonObject? s)
    {
        string Str(string k, string def) => s?[k] is JsonValue v && v.TryGetValue<string>(out var x) && x.Trim().Length > 0 ? x.Trim() : def;
        var w = Str("window", "five_hour");
        if (!UsageView.Windows.Contains(w)) w = "five_hour";
        var p = Str("press", "toggle");
        if (p is not ("toggle" or "refresh" or "open")) p = "toggle";
        return new KeySettings(w, p);
    }
}

/// <summary>Was eine Taste zeigt. <paramref name="Bottom"/> darf einen Zeilenumbruch enthalten.</summary>
public sealed record KeyView(string Caption, string Value, float? Level, string BarColor, string Bottom, bool Dim);

public static class UsageView
{
    public const string Accent = "#56B4E9", Orange = "#F5A524", Red = "#E5484D";

    /// <summary>Auswählbare Fenster, wie sie die Abfrage liefert.</summary>
    public static readonly string[] Windows = ["five_hour", "seven_day", "seven_day_sonnet", "seven_day_opus"];

    public static string Label(string window) => window switch
    {
        "five_hour" => "Sitzung",
        "seven_day" => "Woche",
        "seven_day_sonnet" => "Woche Sonnet",
        "seven_day_opus" => "Woche Opus",
        _ => window,
    };

    /// <summary>Taste „Umschalten“: Sitzung ↔ Woche.</summary>
    public static string Toggle(string window) => window == "five_hour" ? "seven_day" : "five_hour";

    /// <summary>Balkenfarbe: blau, ab 80 % orange, ab 100 % rot.</summary>
    public static string BarColor(double utilization) => utilization >= 100 ? Red : utilization >= 80 ? Orange : Accent;

    /// <summary>„↻ 42 min“, „↻ 2:14 h“, „↻ 3 T 4 h“, „↻ jetzt“.</summary>
    public static string Countdown(DateTimeOffset? resetsAt, DateTimeOffset now)
    {
        if (resetsAt is not { } r) return "";
        var d = r - now;
        if (d <= TimeSpan.FromSeconds(30)) return "↻ jetzt";
        if (d < TimeSpan.FromHours(1)) return $"↻ {Math.Max(1, (int)Math.Ceiling(d.TotalMinutes))} min";
        if (d < TimeSpan.FromHours(24)) return $"↻ {(int)d.TotalHours}:{d.Minutes:00} h";
        return $"↻ {(int)d.TotalDays} T {d.Hours} h";
    }

    public static string Percent(double utilization) =>
        Math.Round(Math.Max(0, utilization)).ToString(CultureInfo.InvariantCulture) + " %";

    public static KeyView For(UsageMonitor m, KeySettings s, DateTimeOffset now) =>
        For(m.State, m.Data, m.Stale, m.Detail, s, now);

    public static KeyView For(MonitorState state, UsageData? data, bool stale, string detail, KeySettings s, DateTimeOffset now)
    {
        var caption = s.Title.Length > 0 ? s.Title : Label(s.Window);
        switch (state)
        {
            case MonitorState.Unknown: return new(caption, "…", null, Accent, "lädt", true);
            case MonitorState.NotLoggedIn: return new(caption, "—", null, Accent, "Claude Code\nanmelden", true);
            case MonitorState.Expired: return new(caption, "—", null, Accent, "Claude Code\nöffnen", true);
            case MonitorState.NoScope: return new(caption, "—", null, Accent, "neu\nanmelden", true);
            case MonitorState.Error: return new(caption, "—", null, Accent, detail.StartsWith("offline") ? "offline" : "Fehler", true);
        }
        var w = data?[s.Window];
        if (w == null) return new(caption, "—", null, Accent, "keine Daten", true);
        var level = (float)Math.Clamp(w.Utilization / 100.0, 0, 1);
        return new(caption, Percent(w.Utilization), level, BarColor(w.Utilization), Countdown(w.ResetsAt, now), stale);
    }
}
