using DeskKit.Core.Layouts;

namespace DeskKit.Host.Rendering;

internal readonly struct FenceTabStrip
{
    internal const float Top = FenceTokens.Header;
    internal const float Bottom = Top + FenceTokens.Header;
    internal readonly IReadOnlyList<FenceTab> Tabs;
    internal readonly int Active;
    internal readonly int First;
    internal readonly int Visible;
    internal readonly float SlotWidth;

    internal FenceTabStrip(IReadOnlyList<FenceTab> tabs, int active, int requestedFirst, float width)
    {
        Tabs = tabs;
        Active = active;
        float available = Math.Max(0, width - 2 * FenceTokens.Padding);
        Visible = Math.Min(tabs.Count, Math.Max(1, (int)(available / FenceTokens.CellWidth)));
        First = Math.Clamp(requestedFirst, 0, tabs.Count - Visible);
        SlotWidth = available / Visible;
    }

    internal int Hit(float x, float y)
    {
        float position = x - FenceTokens.Padding;
        if (y < Top || y >= Bottom || position < 0 || SlotWidth <= 0 || position >= SlotWidth * Visible)
            return -1;
        return First + (int)(position / SlotWidth);
    }
}
