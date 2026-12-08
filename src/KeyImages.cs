using System.Globalization;
using System.Security;
using System.Text;

namespace ClaudeDesktopUsage;

/// <summary>Tastenbild als SVG (144×144): Fenster oben, Prozent groß, Balken, Zeit bis zur Rücksetzung unten.</summary>
public static class KeyImages
{
    const string Fg = "#FFFFFF", Muted = "#9AA0A8", Track = "#34373D";

    public static string Svg(KeyView v)
    {
        var sb = new StringBuilder();
        // Kein Hintergrund: die in BullDeck eingestellte Tastenfarbe bleibt sichtbar
        sb.Append("<svg xmlns='http://www.w3.org/2000/svg' width='144' height='144' viewBox='0 0 144 144'>");
        sb.Append(Text(Fit(v.Caption, 14), 72, 25, 19, Muted, "600"));

        var value = Fit(v.Value, 7);
        float size = value.Length <= 5 ? 40 : 32;
        sb.Append(Text(value, 72, v.Level.HasValue ? 76 : 82, size, v.Dim ? Muted : Fg, "700"));

        if (v.Level is { } lv)
        {
            float w = 112 * Math.Clamp(lv, 0, 1);
            sb.Append("<rect x='16' y='88' width='112' height='8' rx='4' fill='").Append(Track).Append("'/>");
            if (w > 0.5f) sb.Append("<rect x='16' y='88' width='").Append(F(Math.Max(w, 8))).Append("' height='8' rx='4' fill='")
                .Append(v.Dim ? Muted : v.BarColor).Append("'/>");
        }

        var lines = v.Bottom.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (lines.Length == 1) sb.Append(Text(Fit(lines[0], 12), 72, 126, 19, v.Dim ? Muted : Fg, "600"));
        else if (lines.Length >= 2)
        {
            sb.Append(Text(Fit(lines[0], 13), 72, 114, 16, Muted, "600"));
            sb.Append(Text(Fit(lines[1], 13), 72, 134, 16, Muted, "600"));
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
