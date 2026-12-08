using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;

namespace ClaudeDesktopUsage;

/// <summary>
/// Plugin im Stream-Deck/OpenDeck-Format für BullDeck: zeigt die Nutzung von Claude (Sitzung bzw. Woche)
/// in Prozent und die Zeit bis zur nächsten Rücksetzung – dieselben Werte wie in Claude Desktop unter
/// Einstellungen → Nutzung. Die Daten kommen über die Anmeldung von Claude Code (nur gelesen).
///
/// Start: ClaudeDesktopUsage.exe -port P -pluginUUID U -registerEvent registerPlugin -info {...}
///        ClaudeDesktopUsage.exe status   → fragt einmal ab und zeigt das Ergebnis (Diagnose)
/// </summary>
public static class ClaudeDesktopUsagePlugin
{
    public const string ActionUuid = "com.github.bullworks-at.claudedesktopusage.usage";
    public const string UsagePage = "https://claude.ai/settings/usage";

    sealed class Ctx
    {
        public JsonObject Settings = new();
        public string Title = "";
        public string? Image;
    }

    static readonly Dictionary<string, Ctx> Contexts = new();
    static readonly object Lock = new();
    static ClientWebSocket? _ws;
    static readonly SemaphoreSlim SendLock = new(1, 1);
    static UsageMonitor _monitor = null!;
    static Timer? _tick;

    public static int Main(string[] args)
    {
        var dataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "bullworks-at", "ClaudeDesktopUsage");
        Log.ToFile(Path.Combine(dataDir, "claude-desktop-usage.log"));
        var credPath = Credentials.DefaultPath();
        _monitor = new UsageMonitor(new AnthropicUsageSource(), () => Credentials.Read(credPath), () => DateTimeOffset.Now);

        if (args.Length > 0 && args[0] == "status") return StatusReport();

        string Arg(string n) { int i = Array.IndexOf(args, n); return i >= 0 && i + 1 < args.Length ? args[i + 1] : throw new ArgumentException($"{n} fehlt"); }
        var port = int.Parse(Arg("-port"));
        var uuid = Arg("-pluginUUID");
        var reg = Arg("-registerEvent");

        _ws = new ClientWebSocket();
        _ws.ConnectAsync(new Uri($"ws://127.0.0.1:{port}"), default).GetAwaiter().GetResult();
        Send(new JsonObject { ["event"] = reg, ["uuid"] = uuid });
        Log.Info("Claude-Desktop-Usage-Plugin verbunden");

        // Alle 15 s: Restzeit neu zeichnen und – wenn fällig (normal jede Minute) – neu abfragen
        _tick = new Timer(_ => Tick(), null, 1000, 15000);

        var buf = new byte[1 << 16];
        while (_ws.State == WebSocketState.Open)
        {
            var ms = new MemoryStream();
            WebSocketReceiveResult r;
            try
            {
                do { r = _ws.ReceiveAsync(buf, default).GetAwaiter().GetResult(); ms.Write(buf, 0, r.Count); }
                while (!r.EndOfMessage && r.MessageType != WebSocketMessageType.Close);
            }
            catch (WebSocketException) { break; }
            if (r.MessageType == WebSocketMessageType.Close) break;
            try { Handle(JsonNode.Parse(Encoding.UTF8.GetString(ms.ToArray()))!.AsObject()); }
            catch (Exception e) { Log.Error("Nachricht: " + e.Message); }
        }
        _tick.Dispose();
        return 0;
    }

    static void Send(JsonObject m)
    {
        var ws = _ws;
        if (ws?.State != WebSocketState.Open) return;
        SendLock.Wait();
        try { ws.SendAsync(Encoding.UTF8.GetBytes(m.ToJsonString()), WebSocketMessageType.Text, true, default).GetAwaiter().GetResult(); }
        catch (Exception) { }
        finally { SendLock.Release(); }
    }

    static void Handle(JsonObject m)
    {
        var ev = (string?)m["event"]; var ctx = (string?)m["context"];
        var settings = m["payload"]?["settings"] as JsonObject;
        switch (ev)
        {
            case "willAppear":
                if ((string?)m["action"] != ActionUuid) return;
                lock (Lock) Contexts[ctx!] = new Ctx { Settings = (JsonObject?)settings?.DeepClone() ?? new JsonObject() };
                UpdateKey(ctx!);
                Task.Run(() => Refresh(false));
                break;
            case "willDisappear":
                lock (Lock) Contexts.Remove(ctx!);
                break;
            case "didReceiveSettings":
                lock (Lock) if (Contexts.TryGetValue(ctx!, out var c)) c.Settings = (JsonObject?)settings?.DeepClone() ?? new JsonObject();
                UpdateKey(ctx!);
                break;
            case "titleParametersDidChange":
                lock (Lock) if (Contexts.TryGetValue(ctx!, out var tc)) tc.Title = (string?)m["payload"]?["title"] ?? "";
                UpdateKey(ctx!);
                break;
            case "keyDown":
                KeyDown(ctx!);
                break;
            case "sendToPlugin":
                if (m["payload"] is JsonObject p && (string?)p["cmd"] == "status") SendStatus(ctx!);
                break;
        }
    }

    static KeySettings SettingsOf(string ctx)
    {
        lock (Lock) return Contexts.TryGetValue(ctx, out var c) ? KeySettings.Parse(c.Settings) with { Title = c.Title } : KeySettings.Parse(null);
    }

    static void KeyDown(string ctx)
    {
        var s = SettingsOf(ctx);
        switch (s.Press)
        {
            case "open":
                Send(new JsonObject { ["event"] = "openUrl", ["payload"] = new JsonObject { ["url"] = UsagePage } });
                break;
            case "toggle":
            {
                JsonObject copy;
                lock (Lock)
                {
                    if (!Contexts.TryGetValue(ctx, out var c)) return;
                    c.Settings["window"] = UsageView.Toggle(s.Window);
                    copy = (JsonObject)c.Settings.DeepClone();
                }
                Send(new JsonObject { ["event"] = "setSettings", ["context"] = ctx, ["payload"] = copy });
                UpdateKey(ctx);
                break;
            }
        }
        // Jeder Druck fragt (höchstens alle 20 s) sofort neu ab
        Task.Run(() => Refresh(true));
    }

    static async Task Refresh(bool force)
    {
        bool any; lock (Lock) any = Contexts.Count > 0;
        if (!any) return;
        try
        {
            var before = _monitor.State;
            if (await _monitor.RefreshAsync(force))
            {
                if (_monitor.State != before) Log.Info($"Status: {_monitor.State}{(_monitor.Detail.Length > 0 ? " – " + _monitor.Detail : "")}");
                UpdateAll();
                BroadcastStatus();
            }
        }
        catch (Exception e) { Log.Error("Abfrage: " + e.Message); }
    }

    static void Tick()
    {
        UpdateAll();   // Restzeit läuft weiter
        if (_monitor.Due) _ = Refresh(false);
    }

    /// <summary>Bild nur senden, wenn es sich geändert hat.</summary>
    static void UpdateKey(string ctx)
    {
        var img = KeyImages.DataUrl(UsageView.For(_monitor, SettingsOf(ctx), DateTimeOffset.Now));
        lock (Lock) { if (!Contexts.TryGetValue(ctx, out var c) || c.Image == img) return; c.Image = img; }
        Send(new JsonObject { ["event"] = "setImage", ["context"] = ctx, ["payload"] = new JsonObject { ["image"] = img, ["target"] = 0 } });
    }

    static void UpdateAll()
    {
        List<string> all;
        lock (Lock) all = Contexts.Keys.ToList();
        foreach (var c in all) UpdateKey(c);
    }

    // ------------------------------------------------------------------ Einstellungsseite

    static void SendStatus(string ctx) =>
        Send(new JsonObject
        {
            ["event"] = "sendToPropertyInspector", ["context"] = ctx, ["action"] = ActionUuid,
            ["payload"] = new JsonObject { ["type"] = "status", ["text"] = _monitor.StatusText(), ["ok"] = _monitor.State == MonitorState.Ok && !_monitor.Stale },
        });

    static void BroadcastStatus()
    {
        List<string> all;
        lock (Lock) all = Contexts.Keys.ToList();
        foreach (var c in all) SendStatus(c);
    }

    // ------------------------------------------------------------------ Diagnose

    static int StatusReport()
    {
        _monitor.RefreshAsync(force: true).GetAwaiter().GetResult();
        Console.WriteLine(_monitor.StatusText());
        if (_monitor.Data is { } d)
            foreach (var (k, w) in d.Windows)
                Console.WriteLine($"  {UsageView.Label(k),-14} {UsageView.Percent(w.Utilization),6}   {UsageView.Countdown(w.ResetsAt, DateTimeOffset.Now)}");
        return _monitor.State == MonitorState.Ok ? 0 : 2;
    }
}
