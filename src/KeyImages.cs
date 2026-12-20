using System.Globalization;
using System.Security;
using System.Text;

namespace ClaudeDesktopUsage;

/// <summary>Tastenbild als SVG (144×144): oben Sitzung/Woche, unten die Zeit bis zur Rücksetzung und der Balken mit den Prozent (wie Sound Control).</summary>
public static class KeyImages
{
    const string Fg = "#FFFFFF", Muted = "#9AA0A8", Track = "#34373D";

    public static string Svg(KeyView v)
    {
        var sb = new StringBuilder();
        // Kein Hintergrund: die in BullDeck eingestellte Tastenfarbe bleibt sichtbar
        sb.Append("<svg xmlns='http://www.w3.org/2000/svg' width='144' height='144' viewBox='0 0 144 144'>");
        // Oben „Sitzung“/„Woche“ groß wie der App-Name bei Sound Control „App auswählen“
        var cap = Fit(v.Caption, 12);
        float cs = cap.Length <= 6 ? 32 : cap.Length <= 8 ? 28 : cap.Length <= 10 ? 24 : 20;
        sb.Append(Text(cap, 72, 50 + cs * 0.35f, cs, v.Dim ? Muted : Fg, "700"));

        var lines = v.Bottom.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (v.Level.HasValue && lines.Length == 1)
        {
            // Unten statt der Prozentzahl die Zeit bis zur Rücksetzung (der Balken zeigt weiter die Prozent)
            var rest = Fit(lines[0], 11);
            float size = rest.Length <= 6 ? 30 : rest.Length <= 9 ? 24 : 20;
            sb.Append(Text(rest, 72, 112, size, v.Dim ? Muted : Fg, "700"));
        }
        else
        {
            // Keine Daten: Hinweis klein in der Mitte, Wert unten
            if (lines.Length == 1) sb.Append(Text(Fit(lines[0], 14), 72, 86, 16, Muted, "600"));
            else if (lines.Length >= 2)
            {
                sb.Append(Text(Fit(lines[0], 14), 72, 80, 16, Muted, "600"));
                sb.Append(Text(Fit(lines[1], 14), 72, 97, 16, Muted, "600"));
            }
            if (v.Value.Length > 0)
            {
                var value = Fit(v.Value, 11);
                float size = value.Length <= 6 ? 30 : value.Length <= 9 ? 24 : 20;
                sb.Append(Text(value, 72, 112, size, v.Dim ? Muted : Fg, "700"));
            }
        }
        if (v.Level is { } lv)
        {
            float w = 112 * Math.Clamp(lv, 0, 1);
            sb.Append("<rect x='16' y='124' width='112' height='7' rx='3.5' fill='").Append(Track).Append("'/>");
            if (w > 0.5f) sb.Append("<rect x='16' y='124' width='").Append(F(Math.Max(w, 7))).Append("' height='7' rx='3.5' fill='")
                .Append(v.Dim ? Muted : v.BarColor).Append("'/>");
        }
        sb.Append("</svg>");
        return sb.ToString();
    }

    public static string DataUrl(KeyView v) => "data:image/svg+xml;base64," + Convert.ToBase64String(Encoding.UTF8.GetBytes(Svg(v)));

    static string Text(string s, float x, float y, float size, string color, string weight) =>
        $"<text x='{F(x)}' y='{F(y)}' font-family='Segoe UI, Arial, sans-serif' font-size='{F(size)}' font-weight='{weight}' fill='{color}' text-anchor='middle'>{SecurityElement.Escape(s)}</text>";

    static string F(float f) => f.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Zu lange Texte kürzen.</summary>
    public static string Fit(string s, int max) => s.Length <= max ? s : s[..(max - 1)].TrimEnd() + "…";
}
