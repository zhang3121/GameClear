namespace GameClear.App;

internal sealed record ThemePalette(
    string Id, string Name, string Tagline, bool IsLight,
    Color BgTop, Color BgBottom, Color SideTop, Color SideBottom,
    Color CardTop, Color CardBottom, Color CardBorder, Color CardHighlight,
    Color RowBg, Color RowHover, Color CardHover,
    Color Ink, Color TextSoft, Color Muted, Color Subtle,
    Color Accent, Color Accent2, Color AccentInk,
    Color Orange, Color OrangeHot, Color OrangeInk, Color Red, Color Blue, Color Purple);

internal static class ThemePalettes
{
    private static Color H(string h) => ColorTranslator.FromHtml(h);

    internal static readonly IReadOnlyList<ThemePalette> All =
    [
        new("teal", "经典深青", "温润墨绿 · 薄荷微光", false,
            H("#1B3738"), H("#102324"), H("#234143"), H("#163031"),
            H("#213C3B"), H("#102021"), H("#335552"), H("#79E9D1"),
            H("#182B2C"), H("#254243"), H("#1C3434"),
            H("#F3FAF7"), H("#D6EAE4"), H("#A1BDB7"), H("#73958F"),
            H("#52E4B8"), H("#1DC9B3"), H("#05231C"),
            H("#FFB866"), H("#FF9467"), H("#291807"), H("#FF7E8C"), H("#5B9AFF"), H("#A09CFF")),
        new("black", "纯黑 · 曜金", "纯黑底 · 香槟金流光", false,
            H("#000000"), H("#000000"), H("#0B0C0E"), H("#030304"),
            H("#17181B"), H("#070708"), H("#2C2D31"), H("#EFD6A1"),
            H("#0E0F11"), H("#1D1E21"), H("#121316"),
            H("#F6F2E9"), H("#DFD8C8"), H("#A8A092"), H("#716B61"),
            H("#E4C78F"), H("#B89355"), H("#1D1507"),
            H("#FFB866"), H("#F28C5B"), H("#241506"), H("#FF7D88"), H("#76A8FF"), H("#B8A8FF")),
        new("white", "纯白 · 冷玉", "纯白底 · 墨玉与青瓷", true,
            H("#FFFFFF"), H("#F8FAFC"), H("#F3F7FA"), H("#FFFFFF"),
            H("#FFFFFF"), H("#EDF3F5"), H("#D3DEE4"), H("#FFFFFF"),
            H("#F9FBFC"), H("#E8F1F2"), H("#EFF5F6"),
            H("#0B1A20"), H("#243844"), H("#506571"), H("#7A8D97"),
            H("#0B8F7B"), H("#087A73"), H("#FFFFFF"),
            H("#C26708"), H("#B4532A"), H("#FFFFFF"), H("#C92F4B"), H("#2563EB"), H("#6D4BD8")),
        new("violet", "星夜紫 · 极光", "深空紫幕 · 极光霓彩", false,
            H("#1B1233"), H("#0B0718"), H("#251943"), H("#120C22"),
            H("#2A1D46"), H("#130E24"), H("#49336E"), H("#E4B8FF"),
            H("#1A1230"), H("#30214F"), H("#211635"),
            H("#F8F2FF"), H("#DFD1F4"), H("#B4A1D0"), H("#806C9D"),
            H("#C9A6FF"), H("#F08BDD"), H("#22113D"),
            H("#FFB07A"), H("#FF8C83"), H("#2A1208"), H("#FF7D91"), H("#79B5FF"), H("#E0A0FF")),
        new("ocean", "深海蓝 · 极光", "深海钴蓝 · 冰川青光", false,
            H("#0D2740"), H("#06111F"), H("#122F4B"), H("#081829"),
            H("#153653"), H("#0A1B2C"), H("#285171"), H("#9BE7FF"),
            H("#0D2236"), H("#193C59"), H("#112B43"),
            H("#F1F8FF"), H("#CEE2F5"), H("#91B4D0"), H("#6387A4"),
            H("#54D8E8"), H("#4D9EFF"), H("#062230"),
            H("#FFBE78"), H("#FF8F6B"), H("#261705"), H("#FF7D90"), H("#6EC8FF"), H("#A6AEFF"))
    ];

    internal static ThemePalette Get(string? id) =>
        All.FirstOrDefault(p => string.Equals(p.Id, id, StringComparison.OrdinalIgnoreCase)) ?? All[0];
}
