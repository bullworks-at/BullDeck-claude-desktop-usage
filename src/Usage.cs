using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json.Nodes;

namespace ClaudeDesktopUsage;

/// <summary>Ein Nutzungsfenster: Auslastung in Prozent (0–100) und Zeitpunkt der nächsten Rücksetzung.</summary>
public sealed record UsageWindow(double Utilization, DateTimeOffset? ResetsAt);

/// <summary>Antwort der Nutzungsabfrage, nach Fenster (five_hour, seven_day, seven_day_sonnet, seven_day_opus …).</summary>
public sealed class UsageData
{
    public IReadOnlyDictionary<string, UsageWindow> Windows { get; }
    public UsageData(IReadOnlyDictionary<string, UsageWindow> windows) => Windows = windows;

    public UsageWindow? this[string window] => Windows.TryGetValue(window, out var w) ? w : null;

    /// <summary>
    /// {"five_hour":{"utilization":8.0,"resets_at":"2026-01-22T09:00:00Z"},"seven_day":{…},"seven_day_opus":null,…}
    /// Unbekannte Einträge ohne „utilization“ werden übergangen.
    /// </summary>
    public static UsageData? Parse(string json)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(json); }
        catch (System.Text.Json.JsonException) { return null; }
        if (root is not JsonObject o) return null;
        var map = new Dictionary<string, UsageWindow>();
        foreach (var (key, node) in o)
        {
            if (node is not JsonObject w || w["utilization"] is not JsonValue uv) continue;
            double util;
            if (uv.TryGetValue<double>(out var d)) util = d;
            else if (uv.TryGetValue<string>(out var s) && double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var p)) util = p;
            else continue;
            DateTimeOffset? resets = w["resets_at"] is JsonValue rv && rv.TryGetValue<string>(out var rs)
                && DateTimeOffset.TryParse(rs, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var r) ? r : null;
            map[key] = new UsageWindow(util, resets);
        }
        return map.Count == 0 ? null : new UsageData(map);
    }
}

public enum FetchStatus { Ok, Unauthorized, RateLimited, Offline, Failed }

public sealed record FetchResult(FetchStatus Status, UsageData? Data = null, string Detail = "");

/// <summary>Quelle der Nutzungsdaten (austauschbar, damit sich alles ohne Internet testen lässt).</summary>
public interface IUsageSource
{
    Task<FetchResult> FetchAsync(string accessToken, CancellationToken ct = default);
}

/// <summary>
/// Fragt die Nutzung bei Anthropic ab – dieselbe Abfrage, die Claude Code für „/usage“ verwendet.
/// Nicht offiziell dokumentiert; ändert Anthropic sie, zeigt die Taste einen Fehler.
/// </summary>
public sealed class AnthropicUsageSource : IUsageSource
{
    public const string Url = "https://api.anthropic.com/api/oauth/usage";
    public const string Beta = "oauth-2025-04-20";

    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(15) };

    public async Task<FetchResult> FetchAsync(string accessToken, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, Url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        req.Headers.TryAddWithoutValidation("anthropic-beta", Beta);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        req.Headers.UserAgent.ParseAdd("BullDeck-claude-desktop-usage/1.0");
        HttpResponseMessage resp;
        try { resp = await Http.SendAsync(req, ct); }
        // Fehlertext ohne Einzelheiten – sie könnten den Zugangsschlüssel enthalten
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException) { return new(FetchStatus.Offline, Detail: "keine Verbindung"); }
        using (resp)
        {
            var code = (int)resp.StatusCode;
            if (resp.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden) return new(FetchStatus.Unauthorized, Detail: $"HTTP {code}");
            if (resp.StatusCode == HttpStatusCode.TooManyRequests) return new(FetchStatus.RateLimited, Detail: "HTTP 429");
            if (!resp.IsSuccessStatusCode) return new(FetchStatus.Failed, Detail: $"HTTP {code}");
            var data = UsageData.Parse(await resp.Content.ReadAsStringAsync(ct));
            return data == null ? new(FetchStatus.Failed, Detail: "unbekannte Antwort") : new(FetchStatus.Ok, data);
        }
    }
}
