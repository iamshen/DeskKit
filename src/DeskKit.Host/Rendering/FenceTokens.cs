using Microsoft.Win32;
using Windows.Win32.Graphics.Direct2D.Common;

namespace DeskKit.Host.Rendering;

public enum FenceMaterial { Solid, Acrylic }

public enum FenceTheme { System, Light, Dark, Desktop }
public enum FencePalette { Default, Obsidian, Mist, Sky, Sage, Sand, Indigo, DesktopGray, DesktopRed, DesktopOrange, DesktopGreen, DesktopCyan, DesktopBlue, DesktopPurple }

public readonly record struct FenceAppearance(
    FenceTheme Theme = FenceTheme.System,
    FencePalette Palette = FencePalette.Default,
    double? Opacity = null,
    int IconSize = FenceTokens.IconSize, float CornerRadius = FenceTokens.Radius, int TextSize = 12, string FontFamily = "default",
    FenceMaterial Material = FenceMaterial.Solid, int GridSpacing = 0)
{
    public double BodyOpacity => FenceTokens.Resolve(this, false).Body.a;
}

internal static class FenceTokens
{
    internal const float Radius = 8;
    internal const float HighlightRadius = 6;
    internal const float Border = 1;
    internal const float Header = 32;
    internal const float EdgeStrip = 4;
    internal const float HeaderPadding = 10;
    internal const float Padding = 8;
    internal const float CellWidth = 76;
    internal const float CellHeight = 84;
    internal const int IconSize = 32;

    internal readonly record struct Colors(D2D1_COLOR_F Body, D2D1_COLOR_F Title, D2D1_COLOR_F Border, D2D1_COLOR_F Text, D2D1_COLOR_F Selection);

    internal static Colors Resolve(FenceAppearance appearance, bool hovered)
    {
        bool dark = appearance.Theme is FenceTheme.Dark || (appearance.Theme is FenceTheme.System &&
            Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0);
        Colors lightColors = new(Color(0xF7F9FC, .70f), Color(0xFFFFFF, .82f), Color(0x0F172A, .10f), Color(0x1F2937, 1), Color(0x2563EB, .16f));
        Colors darkColors = new(Color(0x181A1F, .62f), Color(0x101216, .74f), Color(0xFFFFFF, .12f), Color(0xF3F4F6, 1), Color(0x3B82F6, .32f));
        Colors theme = dark ? darkColors : lightColors;
        Colors colors = appearance.Palette switch
        {
            FencePalette.Obsidian => darkColors,
            FencePalette.Mist => lightColors,
            FencePalette.Sky => Accent(theme, dark ? 0x16263Au : 0xEBF5FFu, dark ? .66f : .72f, 0x3B82F6, .28f),
            FencePalette.Sage => Accent(theme, dark ? 0x152A22u : 0xECFDF5u, dark ? .66f : .72f, 0x10B981, .28f),
            FencePalette.Sand => Accent(theme, dark ? 0x28241Eu : 0xFBF8F3u, dark ? .66f : .74f, 0xD97706, .24f),
            FencePalette.Indigo => new(Color(0x1E2235, .66f), Color(0x151828, .78f), Color(0xA5B4FC, .16f), Color(0xEEF2FF, 1), Color(0x6366F1, .34f)),
            FencePalette.DesktopGray => Desktop(0x000000),
            FencePalette.DesktopRed => Desktop(0xF7787A),
            FencePalette.DesktopOrange => Desktop(0xFFB260),
            FencePalette.DesktopGreen => Desktop(0x7EE660),
            FencePalette.DesktopCyan => Desktop(0x64D7E3),
            FencePalette.DesktopBlue => Desktop(0x7E9DEE),
            FencePalette.DesktopPurple => Desktop(0xCD6DE3),
            _ => appearance.Theme == FenceTheme.Desktop ? Desktop(0x000000) : theme
        };

        if (appearance.Opacity is not double requested)
            return colors;

        float opacity = (float)Math.Clamp(requested, 0, 1);
        float relative = opacity / colors.Body.a;
        return colors with
        {
            Body = WithAlpha(colors.Body, opacity),
            Title = WithAlpha(colors.Title, opacity == 0 && hovered ? colors.Title.a / 4 : Math.Min(1, colors.Title.a * relative)),
            Border = WithAlpha(colors.Border, opacity == 0 && hovered ? colors.Border.a / 2 : Math.Min(colors.Border.a, colors.Border.a * relative))
        };
    }

    private static Colors Desktop(uint rgb)
    {
        D2D1_COLOR_F body = Color(rgb, .19f);
        return new(body, new D2D1_COLOR_F { r = body.r * .56f, g = body.g * .56f, b = body.b * .56f, a = .30f },
            Color(0xFFFFFF, .09f), Color(0xFFFFFF, 1), Color(0x3B82F6, .32f));
    }

    private static Colors Accent(Colors theme, uint rgb, float alpha, uint accent, float selection)
    {
        D2D1_COLOR_F body = Color(rgb, alpha);
        return theme with
        {
            Body = body,
            Title = new D2D1_COLOR_F { r = body.r * .92f, g = body.g * .92f, b = body.b * .92f, a = Math.Min(1, alpha + .12f) },
            Selection = Color(accent, selection)
        };
    }

    internal static D2D1_COLOR_F Color(uint rgb, float alpha) => new()
    {
        r = (rgb >> 16 & 255) / 255f,
        g = (rgb >> 8 & 255) / 255f,
        b = (rgb & 255) / 255f,
        a = alpha
    };

    private static D2D1_COLOR_F WithAlpha(D2D1_COLOR_F color, float alpha)
    {
        color.a = alpha;
        return color;
    }
}
