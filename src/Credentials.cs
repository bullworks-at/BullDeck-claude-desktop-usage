using System.Text.Json.Nodes;

namespace ClaudeDesktopUsage;

/// <summary>Zugang aus der Anmeldung von Claude Code (nur gelesen, nie verändert).</summary>
public sealed record OAuthToken(string AccessToken, DateTimeOffset? ExpiresAt, IReadOnlyList<string> Scopes, string Plan)
{
    /// <summary>Abgelaufen (mit einer Minute Puffer, damit keine Abfrage kurz vor Ablauf scheitert).</summary>
    public bool IsExpired(DateTimeOffset now) => ExpiresAt is { } e && e <= now.AddMinutes(1);

    /// <summary>Die Nutzungsabfrage braucht das Recht „user:profile“. Fehlt die Liste ganz, wird es einfach versucht.</summary>
    public bool HasProfileScope => Scopes.Count == 0 || Scopes.Contains("user:profile");

    // Der Zugangsschlüssel darf nie in einem Protokoll landen
    public override string ToString() => $"OAuthToken(Plan={Plan}, ExpiresAt={ExpiresAt:u})";
}

public enum CredentialStatus { Ok, Missing, Invalid }

public sealed record CredentialResult(CredentialStatus Status, OAuthToken? Token, string Path);

/// <summary>
/// Liest die Anmeldung von Claude Code: <c>%USERPROFILE%\.claude\.credentials.json</c>
/// (bzw. <c>%CLAUDE_CONFIG_DIR%\.credentials.json</c>), Abschnitt <c>claudeAiOauth</c>.
/// </summary>
public static class Credentials
{
    public static string DefaultPath()
    {
        var dir = Environment.GetEnvironmentVariable("CLAUDE_CONFIG_DIR");
        if (string.IsNullOrWhiteSpace(dir))
            dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude");
        return System.IO.Path.Combine(dir, ".credentials.json");
    }

    public static CredentialResult Read(string path)
    {
        string json;
        try
        {
            if (!File.Exists(path)) return new(CredentialStatus.Missing, null, path);
            // Claude Code kann die Datei gerade schreiben – lesend mit FileShare öffnen
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            json = sr.ReadToEnd();
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return new(CredentialStatus.Invalid, null, path); }
        var token = Parse(json);
        return new(token == null ? CredentialStatus.Invalid : CredentialStatus.Ok, token, path);
    }

    /// <summary>{"claudeAiOauth":{"accessToken":"…","expiresAt":1765000000000,"scopes":[…],"subscriptionType":"max"}}</summary>
    public static OAuthToken? Parse(string json)
    {
        JsonNode? root;
        try { root = JsonNode.Parse(json); }
        catch (System.Text.Json.JsonException) { return null; }
        if (root?["claudeAiOauth"] is not JsonObject o) return null;
        if (o["accessToken"] is not JsonValue av || !av.TryGetValue<string>(out var access) || string.IsNullOrWhiteSpace(access)) return null;

        DateTimeOffset? expires = null;
        if (o["expiresAt"] is JsonValue ev)
        {
            if (ev.TryGetValue<long>(out var ms)) expires = DateTimeOffset.FromUnixTimeMilliseconds(ms);
            else if (ev.TryGetValue<double>(out var d)) expires = DateTimeOffset.FromUnixTimeMilliseconds((long)d);
            else if (ev.TryGetValue<string>(out var s) && DateTimeOffset.TryParse(s, out var p)) expires = p;
        }
        var scopes = o["scopes"] is JsonArray a
            ? a.Select(n => n is JsonValue v && v.TryGetValue<string>(out var x) ? x : null).Where(x => x != null).Cast<string>().ToList()
            : [];
        var plan = o["subscriptionType"] is JsonValue pv && pv.TryGetValue<string>(out var ps) ? ps : "";
        return new OAuthToken(access, expires, scopes, plan);
    }
}
