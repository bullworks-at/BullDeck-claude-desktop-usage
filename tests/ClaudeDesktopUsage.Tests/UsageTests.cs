using System.Text.Json.Nodes;
using System.Xml.Linq;
using Xunit;

namespace ClaudeDesktopUsage.Tests;

public class CredentialTests
{
    [Fact]
    public void Parses_claude_code_credentials()
    {
        var t = Credentials.Parse("""{"claudeAiOauth":{"accessToken":"sk-ant-oat01-x","refreshToken":"r","expiresAt":1800000000000,"scopes":["user:inference","user:profile"],"subscriptionType":"max"}}""");
        Assert.NotNull(t);
        Assert.Equal("sk-ant-oat01-x", t!.AccessToken);
        Assert.Equal(DateTimeOffset.FromUnixTimeMilliseconds(1800000000000), t.ExpiresAt);
        Assert.True(t.HasProfileScope);
        Assert.Equal("max", t.Plan);
        Assert.DoesNotContain("sk-ant", t.ToString());   // Schlüssel nie im Text
    }

    [Theory]
    [InlineData("")]
    [InlineData("{}")]
    [InlineData("""{"claudeAiOauth":{}}""")]
    [InlineData("""{"claudeAiOauth":{"accessToken":""}}""")]
    [InlineData("kein json")]
    public void Invalid_credentials_give_null(string json) => Assert.Null(Credentials.Parse(json));

    [Fact]
    public void Missing_profile_scope_is_detected()
    {
        var t = Credentials.Parse("""{"claudeAiOauth":{"accessToken":"a","scopes":["user:inference"]}}""")!;
        Assert.False(t.HasProfileScope);
    }

    [Fact]
    public void Expiry_has_one_minute_buffer()
    {
        var now = DateTimeOffset.Parse("2026-12-08T17:00:00Z");
        var t = new OAuthToken("a", now.AddSeconds(30), [], "");
        Assert.True(t.IsExpired(now));
        Assert.False((t with { ExpiresAt = now.AddMinutes(5) }).IsExpired(now));
        Assert.False((t with { ExpiresAt = null }).IsExpired(now));
    }

    [Fact]
    public void Reads_file_and_reports_missing()
    {
        var dir = Directory.CreateTempSubdirectory();
        var path = Path.Combine(dir.FullName, ".credentials.json");
        Assert.Equal(CredentialStatus.Missing, Credentials.Read(path).Status);
        File.WriteAllText(path, """{"claudeAiOauth":{"accessToken":"a"}}""");
        Assert.Equal(CredentialStatus.Ok, Credentials.Read(path).Status);
        File.WriteAllText(path, "kaputt");
        Assert.Equal(CredentialStatus.Invalid, Credentials.Read(path).Status);
        dir.Delete(true);
    }
}

public class UsageDataTests
{
    [Fact]
    public void Parses_usage_response()
    {
        var d = UsageData.Parse("""
            {"five_hour":{"utilization":42.0,"resets_at":"2026-12-08T19:00:00+00:00"},
             "seven_day":{"utilization":17,"resets_at":"2026-12-12T08:00:00Z"},
             "seven_day_opus":null,
             "extra_usage":{"is_enabled":false}}
            """)!;
        Assert.Equal(42, d["five_hour"]!.Utilization);
        Assert.Equal(DateTimeOffset.Parse("2026-12-08T19:00:00Z"), d["five_hour"]!.ResetsAt);
        Assert.Equal(17, d["seven_day"]!.Utilization);
        Assert.Null(d["seven_day_opus"]);
        Assert.Null(d["extra_usage"]);
    }

    [Fact]
    public void Missing_reset_time_is_null()
    {
        var d = UsageData.Parse("""{"five_hour":{"utilization":0,"resets_at":null}}""")!;
        Assert.Null(d["five_hour"]!.ResetsAt);
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("{}")]
    [InlineData("<html>")]
    public void Unknown_response_gives_null(string json) => Assert.Null(UsageData.Parse(json));
}

public class ViewTests
{
    static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-08T17:00:00Z");

    [Theory]
    [InlineData(0, "↻ jetzt")]
    [InlineData(20, "↻ jetzt")]
    [InlineData(61, "↻ 2 min")]
    [InlineData(42 * 60, "↻ 42 min")]
    [InlineData(2 * 3600 + 14 * 60, "↻ 2:14 h")]
    [InlineData(23 * 3600 + 59 * 60, "↻ 23:59 h")]
    [InlineData(3 * 86400 + 4 * 3600 + 30 * 60, "↻ 3 T 4 h")]
    public void Countdown_formats(int seconds, string expected) =>
        Assert.Equal(expected, UsageView.Countdown(Now.AddSeconds(seconds), Now));

    [Theory]
    [InlineData(10, UsageView.Accent)]
    [InlineData(79.9, UsageView.Accent)]
    [InlineData(80, UsageView.Orange)]
    [InlineData(100, UsageView.Red)]
    public void Bar_color_by_level(double util, string color) => Assert.Equal(color, UsageView.BarColor(util));

    static UsageData Data(double five = 42, double week = 17) => new(new Dictionary<string, UsageWindow>
    {
        ["five_hour"] = new(five, Now.AddHours(2).AddMinutes(14)),
        ["seven_day"] = new(week, Now.AddDays(3).AddHours(4)),
    });

    [Fact]
    public void Ok_shows_percent_bar_and_countdown()
    {
        var v = UsageView.For(MonitorState.Ok, Data(), false, "", KeySettings.Parse(null), Now);
        Assert.Equal("Sitzung", v.Caption);
        Assert.Equal("42 %", v.Value);
        Assert.Equal(0.42f, v.Level!.Value, 3);
        Assert.Equal("↻ 2:14 h", v.Bottom);
        Assert.False(v.Dim);
    }

    [Fact]
    public void Week_and_title()
    {
        var s = KeySettings.Parse(JsonNode.Parse("""{"window":"seven_day"}""") as JsonObject) with { Title = "Claude" };
        var v = UsageView.For(MonitorState.Ok, Data(), false, "", s, Now);
        Assert.Equal("Claude", v.Caption);
        Assert.Equal("17 %", v.Value);
        Assert.Equal("↻ 3 T 4 h", v.Bottom);
    }

    [Fact]
    public void Window_without_data()
    {
        var s = KeySettings.Parse(JsonNode.Parse("""{"window":"seven_day_opus"}""") as JsonObject);
        var v = UsageView.For(MonitorState.Ok, Data(), false, "", s, Now);
        Assert.Equal("—", v.Value);
        Assert.Equal("keine Daten", v.Bottom);
    }

    [Theory]
    [InlineData(MonitorState.Expired, "Claude Code\nöffnen")]
    [InlineData(MonitorState.NotLoggedIn, "Claude Code\nanmelden")]
    public void Problem_states_tell_what_to_do(MonitorState st, string bottom)
    {
        var v = UsageView.For(st, null, false, "", KeySettings.Parse(null), Now);
        Assert.Equal(bottom, v.Bottom);
        Assert.True(v.Dim);
        Assert.Null(v.Level);
    }

    [Fact]
    public void Settings_fall_back_to_defaults()
    {
        var s = KeySettings.Parse(JsonNode.Parse("""{"window":"quatsch","press":"x"}""") as JsonObject);
        Assert.Equal("five_hour", s.Window);
        Assert.Equal("toggle", s.Press);
        Assert.Equal("seven_day", UsageView.Toggle("five_hour"));
        Assert.Equal("five_hour", UsageView.Toggle("seven_day_opus"));
    }

    [Fact]
    public void Svg_is_valid_and_escaped()
    {
        var svg = KeyImages.Svg(new KeyView("A&B", "42 %", 0.42f, UsageView.Orange, "Claude Code\nöffnen", false));
        XElement.Parse(svg);
        Assert.Contains("A&amp;B", svg);
        Assert.Contains("width='47.04'", svg);   // 112 × 0,42
        Assert.Contains(UsageView.Orange, svg);
        Assert.DoesNotContain("<rect width='144'", svg);   // kein Hintergrund
    }
}

public class MonitorTests
{
    sealed class FakeSource : IUsageSource
    {
        public Queue<FetchResult> Results = new();
        public int Calls;
        public string? LastToken;
        public Task<FetchResult> FetchAsync(string accessToken, CancellationToken ct = default)
        {
            Calls++; LastToken = accessToken;
            return Task.FromResult(Results.Count > 0 ? Results.Dequeue() : new FetchResult(FetchStatus.Failed));
        }
    }

    DateTimeOffset _now = DateTimeOffset.Parse("2026-12-08T17:00:00Z");
    CredentialResult _cred;
    readonly FakeSource _src = new();
    readonly UsageMonitor _m;

    public MonitorTests()
    {
        _cred = Ok(_now.AddHours(3));
        _m = new UsageMonitor(_src, () => _cred, () => _now);
    }

    static CredentialResult Ok(DateTimeOffset expires) =>
        new(CredentialStatus.Ok, new OAuthToken("tok", expires, ["user:profile"], "max"), "x");

    static FetchResult Good(double five) => new(FetchStatus.Ok, new UsageData(new Dictionary<string, UsageWindow> { ["five_hour"] = new(five, null) }));

    [Fact]
    public async Task Fetches_once_per_minute()
    {
        _src.Results.Enqueue(Good(10));
        await _m.RefreshAsync();
        Assert.Equal(MonitorState.Ok, _m.State);
        Assert.Equal("tok", _src.LastToken);
        _now = _now.AddSeconds(30);
        Assert.False(await _m.RefreshAsync());
        Assert.Equal(1, _src.Calls);
        _now = _now.AddSeconds(31);
        _src.Results.Enqueue(Good(11));
        Assert.True(await _m.RefreshAsync());
        Assert.Equal(11, _m.Data!["five_hour"]!.Utilization);
    }

    [Fact]
    public async Task Forced_refresh_is_limited()
    {
        _src.Results.Enqueue(Good(10));
        await _m.RefreshAsync(force: true);
        _now = _now.AddSeconds(5);
        await _m.RefreshAsync(force: true);
        Assert.Equal(1, _src.Calls);
        _now = _now.AddSeconds(20);
        await _m.RefreshAsync(force: true);
        Assert.Equal(2, _src.Calls);
    }

    [Fact]
    public async Task Expired_token_is_not_used_and_recovers()
    {
        _cred = Ok(_now.AddSeconds(-10));
        await _m.RefreshAsync();
        Assert.Equal(MonitorState.Expired, _m.State);
        Assert.Equal(0, _src.Calls);
        // Claude Code erneuert die Anmeldung → nach kurzer Zeit geht es weiter
        _cred = Ok(_now.AddHours(8));
        _now = _now.AddSeconds(21);
        _src.Results.Enqueue(Good(5));
        await _m.RefreshAsync();
        Assert.Equal(MonitorState.Ok, _m.State);
    }

    [Fact]
    public async Task Unauthorized_counts_as_expired()
    {
        _src.Results.Enqueue(new FetchResult(FetchStatus.Unauthorized));
        await _m.RefreshAsync();
        Assert.Equal(MonitorState.Expired, _m.State);
    }

    [Fact]
    public async Task Missing_login()
    {
        _cred = new(CredentialStatus.Missing, null, @"C:\Users\x\.claude\.credentials.json");
        await _m.RefreshAsync();
        Assert.Equal(MonitorState.NotLoggedIn, _m.State);
        Assert.Contains(".credentials.json", _m.StatusText());
    }

    [Fact]
    public async Task Errors_keep_recent_data_as_stale()
    {
        _src.Results.Enqueue(Good(40));
        await _m.RefreshAsync();
        _now = _now.AddMinutes(1);
        _src.Results.Enqueue(new FetchResult(FetchStatus.Offline));
        await _m.RefreshAsync();
        Assert.Equal(MonitorState.Ok, _m.State);
        Assert.True(_m.Stale);
        Assert.Equal(40, _m.Data!["five_hour"]!.Utilization);
        // nach Fehler erst in 2 Minuten wieder
        _now = _now.AddMinutes(1);
        Assert.False(_m.Due);
        // zu alt → Fehler statt veralteter Zahl
        _now = _now.AddMinutes(40);
        _src.Results.Enqueue(new FetchResult(FetchStatus.Offline));
        await _m.RefreshAsync();
        Assert.Equal(MonitorState.Error, _m.State);
        Assert.Null(_m.Data);
    }

    [Fact]
    public async Task Rate_limit_waits_five_minutes()
    {
        _src.Results.Enqueue(new FetchResult(FetchStatus.RateLimited));
        await _m.RefreshAsync();
        _now = _now.AddMinutes(4);
        Assert.False(_m.Due);
        _now = _now.AddMinutes(1);
        Assert.True(_m.Due);
    }

    [Fact]
    public async Task Status_text_never_contains_token()
    {
        _src.Results.Enqueue(Good(1));
        await _m.RefreshAsync();
        Assert.DoesNotContain("tok", _m.StatusText());
        Assert.Contains("Max", _m.StatusText());
    }
}
