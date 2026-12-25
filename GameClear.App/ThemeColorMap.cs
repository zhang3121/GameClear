namespace GameClear.App;

/// <summary>Maps the original semantic teal literals into a selected palette.</summary>
internal static class ThemeColorMap
{
    private static readonly Dictionary<string, string> Roles = new(StringComparer.OrdinalIgnoreCase)
    {
        ["#52e4b8"] = "accent", ["#49f0b4"] = "accent", ["#64f4ba"] = "accent",
        ["#1dc9b3"] = "accent2", ["#27e1db"] = "accent2", ["#34e0d0"] = "accent2", ["#16bdd6"] = "accent2", ["#1ac7c5"] = "accent2", ["#7bffd6"] = "accent2", ["#78f7d0"] = "accent",
        ["#70a99e"] = "accent2", ["#99ddcc"] = "accent", ["#628f88"] = "accent2",
        ["#06251e"] = "accentInk", ["#06201b"] = "accentInk", ["#05211b"] = "accentInk",
        ["#2b1a08"] = "orangeInk", ["#241407"] = "orangeInk",
        ["#ffb866"] = "orange", ["#ffb454"] = "orange", ["#ffc56e"] = "orange", ["#ffc857"] = "orange", ["#ffce73"] = "orange",
        ["#ff9467"] = "orangeHot", ["#ff9470"] = "orangeHot", ["#ff7e57"] = "orangeHot", ["#ff8c83"] = "orangeHot", ["#ffac7c"] = "orangeHot",
        ["#ff7e8c"] = "red", ["#ff6f82"] = "red", ["#ff6b73"] = "red",
        ["#5b9aff"] = "blue", ["#4fc3f7"] = "blue", ["#56b8ff"] = "blue", ["#80b8ff"] = "blue", ["#48b7ff"] = "blue", ["#7c9cff"] = "blue",
        ["#9194ff"] = "purple", ["#a09cff"] = "purple"
    };

    internal static Color Map(string hex, Color raw, ThemePalette p)
    {
        if (hex is "#ffffff" or "#000000" or "#fff" or "#000") return raw;
        if (Roles.TryGetValue(hex, out string? role)) return Role(p, role);
        float b = raw.GetBrightness(), sat = raw.GetSaturation();
        if (b > 0.48f && sat < 0.24f) return b > 0.78f ? p.Ink : Mix(p.Ink, p.Muted, Math.Clamp((0.78f - b) / 0.3f, 0, 1));
        if (b > 0.48f)
        {
            // Saturated foreground/warning colours need darker ink on a white surface.
            if (p.IsLight) return DarkenForLight(raw, 0.46f);
            return raw;
        }
        if (p.IsLight)
        {
            (float at, string color)[] stops = [(0.045f, "#D3DDE6"), (0.10f, "#E2EAF0"), (0.15f, "#EDF2F6"), (0.20f, "#F5F8FA"), (0.26f, "#E8F1F2"), (0.33f, "#D9E8EA"), (0.42f, "#CDDDE2")];
            for (int i = 0; i < stops.Length - 1; i++)
            {
                if (b <= stops[i + 1].at)
                {
                    float t = Math.Clamp((b - stops[i].at) / (stops[i + 1].at - stops[i].at), 0, 1);
                    return Mix(ColorTranslator.FromHtml(stops[i].color), ColorTranslator.FromHtml(stops[i + 1].color), t);
                }
            }
            return ColorTranslator.FromHtml(stops[^1].color);
        }
        float darkT = Math.Clamp((b - 0.055f) / 0.37f, 0, 1);
        return Mix(p.CardBottom, p.CardBorder, darkT);
    }

    private static Color Role(ThemePalette p, string role) => role switch
    {
        "accent" => p.Accent, "accent2" => p.Accent2, "accentInk" => p.AccentInk,
        "orange" => p.Orange, "orangeHot" => p.OrangeHot, "orangeInk" => p.OrangeInk,
        "red" => p.Red, "blue" => p.Blue, "purple" => p.Purple, _ => p.Ink
    };

    private static Color Mix(Color a, Color b, float t)
    {
        t = Math.Clamp(t, 0, 1);
        return Color.FromArgb((int)Math.Round(a.R + (b.R - a.R) * t), (int)Math.Round(a.G + (b.G - a.G) * t), (int)Math.Round(a.B + (b.B - a.B) * t));
    }

    private static Color DarkenForLight(Color c, float targetBrightness)
    {
        float b = c.GetBrightness();
        if (b <= targetBrightness) return c;
        float k = targetBrightness / Math.Max(0.01f, b);
        return Color.FromArgb((int)(c.R * k), (int)(c.G * k), (int)(c.B * k));
    }
}
