namespace DeskKit.Core.Notes;

public static class NoteColorPresets
{
    public const string WarmYellow = "warm_yellow";
    public const string MintGreen = "mint_green";
    public const string SkyBlue = "sky_blue";
    public const string CherryPink = "cherry_pink";
    public const string Lavender = "lavender";
    public const string Monochrome = "monochrome";

    private static readonly string[] Ordered =
        [WarmYellow, MintGreen, SkyBlue, CherryPink, Lavender, Monochrome];

    public static ReadOnlySpan<string> All => Ordered;

    public static bool Contains(string preset) => Array.IndexOf(Ordered, preset) >= 0;

    public static string Next(string current)
    {
        int index = Math.Max(0, Array.IndexOf(Ordered, current));
        return Ordered[(index + 1) % Ordered.Length];
    }

    public static string Name(string preset, bool dark) => preset switch
    {
        MintGreen => "薄荷绿",
        SkyBlue => "晴空蓝",
        CherryPink => "樱花粉",
        Lavender => "薰衣草紫",
        Monochrome => dark ? "石墨灰" : "极简白",
        _ => "暖鹅黄"
    };
}
