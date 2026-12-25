using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace GameClear.App;

internal static class Theme
{
    internal static float Scale { get; set; } = 1f;

    internal static string ThemeId { get; private set; } = "teal";
    internal static ThemePalette P => ThemePalettes.Get(ThemeId);
    internal static void UseTheme(string? id) { ThemeId = ThemePalettes.Get(id).Id; }

    internal static Color Bg => P.BgBottom;
    internal static Color BgTop => P.BgTop;
    internal static Color Card => P.CardTop;
    internal static Color CardBorder => P.CardBorder;
    internal static Color Row => P.RowBg;
    internal static Color RowHover => P.RowHover;
    internal static Color Track => P.CardBorder;
    internal static Color Text => P.Ink;
    internal static Color TextSoft => P.TextSoft;
    internal static Color Muted => P.Muted;
    internal static Color Subtle => P.Subtle;
    internal static Color Accent => P.Accent;
    internal static Color AccentTeal => P.Accent2;
    internal static Color AccentBlue => P.Blue;
    internal static Color Gpu => P.Purple;
    internal static Color Active => P.Orange;
    internal static Color ActiveHot => P.OrangeHot;
    internal static Color Danger => P.Red;
    internal static Color Pill => P.CardBottom;

    internal static readonly Font HeroTitle = F(41, FontStyle.Bold);
    internal static readonly Font HeroEyebrow = F(12, FontStyle.Bold);
    internal static readonly Font HeroDesc = F(16.5f);
    internal static readonly Font HeroSmall = F(13);
    internal static readonly Font ButtonTitle = F(27, FontStyle.Bold);
    internal static readonly Font ButtonSub = F(12.5f, FontStyle.Bold);
    internal static readonly Font MetricLabel = F(13.5f);
    internal static readonly Font MetricValue = F(29, FontStyle.Bold);
    internal static readonly Font MetricUnit = F(15, FontStyle.Bold);
    internal static readonly Font MetricSub = F(12);
    internal static readonly Font Section = F(16, FontStyle.Bold);
    internal static readonly Font HeaderSmall = F(12.5f, FontStyle.Bold);
    internal static readonly Font RowTitle = F(15, FontStyle.Bold);
    internal static readonly Font RowDetail = F(11.5f);
    internal static readonly Font RowMeta = F(13);
    internal static readonly Font RowMini = F(11.5f, FontStyle.Bold);
    internal static readonly Font RowGlyph = F(14, FontStyle.Bold);
    internal static readonly Font Link = F(12.5f, FontStyle.Bold);
    internal static readonly Font Footer = F(13);
    internal static readonly Font Titlebar = F(21, FontStyle.Bold);
    internal static readonly Font Tiny = F(10.5f, FontStyle.Bold);
    internal static readonly Font DialogTitle = F(26, FontStyle.Bold);
    internal static readonly Font DialogBody = F(14.5f);
    internal static readonly Font DialogButton = F(14, FontStyle.Bold);

    internal static Font F(float px, FontStyle style = FontStyle.Regular) =>
        new("Microsoft YaHei UI", px, style, GraphicsUnit.Pixel);

    internal static Color Hex(string hex)
    {
        var raw = ColorTranslator.FromHtml(hex);
        return ThemeId == "teal" ? raw : ThemeColorMap.Map(hex.ToLowerInvariant(), raw, P);
    }
    internal static Color A(Color c, int alpha) => Color.FromArgb(Math.Clamp(alpha, 0, 255), c.R, c.G, c.B);

    internal static GraphicsPath Round(RectangleF r, float radius)
    {
        var path = new GraphicsPath();
        float d = Math.Min(radius * 2f, Math.Min(r.Width, r.Height));
        if (d <= 0.1f) { path.AddRectangle(r); return path; }
        path.AddArc(r.X, r.Y, d, d, 180, 90);
        path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    internal static void FillRound(Graphics g, Color color, RectangleF r, float radius)
    {
        using var path = Round(r, radius);
        if (color == Card && r.Width >= 78 && r.Height >= 56)
        {
            using var baseBrush = new LinearGradientBrush(r, P.CardTop, P.CardBottom, 32f) { WrapMode = WrapMode.TileFlipXY };
            g.FillPath(baseBrush, path);
            using var wash = new LinearGradientBrush(r, A(P.Accent, P.IsLight ? 13 : 22), A(P.Accent, 0), 42f);
            g.FillPath(wash, path);
            using var edge = new Pen(A(P.CardHighlight, P.IsLight ? 170 : 38), 0.8f);
            g.DrawPath(edge, path);
            return;
        }
        using var b = new SolidBrush(color);
        g.FillPath(b, path);
    }

    internal static void StrokeRound(Graphics g, Color color, RectangleF r, float radius, float width = 1f)
    {
        using var path = Round(r, radius);
        using var p = new Pen(color, width);
        g.DrawPath(p, path);
    }

    internal static void DrawText(Graphics g, string text, Font font, Color color, RectangleF rect,
        StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center,
        bool wrap = false, bool ellipsis = true)
    {
        using var brush = new SolidBrush(color);
        using var fmt = new StringFormat(StringFormat.GenericTypographic)
        {
            Alignment = h,
            LineAlignment = v,
            Trimming = ellipsis ? StringTrimming.EllipsisCharacter : StringTrimming.None,
            FormatFlags = wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap
        };
        if (wrap) fmt.Trimming = StringTrimming.EllipsisWord;
        g.DrawString(text ?? "", font, brush, rect, fmt);
    }

    internal static void Prepare(Graphics g)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        g.ScaleTransform(Scale, Scale);
    }

    internal static RectangleF R(float x, float y, float w, float h) => new(x, y, w, h);

    internal static void Glow(Graphics g, Color color, RectangleF rect, float radius, int layers = 4)
    {
        for (int i = layers; i >= 1; i--)
        {
            float grow = i * 3.2f;
            var r = RectangleF.Inflate(rect, grow, grow);
            using var path = Round(r, radius + grow);
            using var b = new SolidBrush(A(color, 12 - i));
            g.FillPath(b, path);
        }
    }
}
