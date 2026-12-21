namespace DeskKit.Host.Rendering;

internal readonly struct FenceCells
{
    internal FenceCells(float availableWidth, float availableHeight, int desiredIcon, bool list, bool tabbed, int textSize, int spacing, bool categories = false)
    {
        Icon = desiredIcon is 24 or 32 or 48 or 64 ? desiredIcon : FenceTokens.IconSize;
        float contentWidth = Math.Max(1, availableWidth - FenceTokens.Padding * 2);
        Width = list ? contentWidth : Math.Min(contentWidth, FenceTokens.CellWidth + Icon - FenceTokens.IconSize);
        Height = list ? Icon + FenceTokens.Padding : FenceTokens.CellHeight + Icon - FenceTokens.IconSize + (textSize - 12) * 2.5f;
        Gap = list ? 0 : spacing;
        Columns = list ? 1 : Math.Max(1, (int)((contentWidth + Gap) / ColumnStride));
        Top = (tabbed ? FenceTabStrip.Bottom : FenceTokens.Header) + FenceTokens.Padding + (categories ? DesktopFenceWindow.CategoryHeight : 0);
        VisibleRows = Math.Max(0, (int)Math.Ceiling((availableHeight - Top - FenceTokens.Padding) / RowStride));
    }

    internal float Icon { get; }
    internal float Gap { get; }
    internal float ColumnStride => Width + Gap;
    internal float RowStride => Height + Gap;
    internal float Width { get; }
    internal float Height { get; }
    internal int Columns { get; }
    internal int VisibleRows { get; }
    internal float Top { get; }

    internal float MaximumScroll(int count, float height)
    {
        int rows = (count + Columns - 1) / Columns;
        return Math.Max(0, rows * RowStride - Gap - Math.Max(0, height - Top - FenceTokens.Padding));
    }

    internal (float X, float Y) Origin(int visibleIndex) =>
        (FenceTokens.Padding + visibleIndex % Columns * ColumnStride, Top + visibleIndex / Columns * RowStride);
}
