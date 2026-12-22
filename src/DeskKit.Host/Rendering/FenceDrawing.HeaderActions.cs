using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;

namespace DeskKit.Host.Rendering;

internal readonly record struct FenceHeaderActions(float Width, int Count)
{
    internal const float Size = 24;
    internal const float MinimumWidth = 12;
    internal const float Top = (FenceTokens.Header - Size) / 2;
    internal float ButtonWidth
    {
        get
        {
            float available = Math.Max(0, Width - 2 * FenceTokens.HeaderPadding);
            int count = Math.Max(1, Count);
            float withTitle = Math.Clamp((available - FenceTokens.Header) / count, MinimumWidth, Size);
            return Math.Min(withTitle, available / count);
        }
    }
    internal float Left(int index) => Width - FenceTokens.HeaderPadding - (Count - index) * ButtonWidth;
}

internal sealed unsafe partial class FenceDrawing
{
    private void DrawHeaderActions(FenceHeaderActions layout, bool collapsed, float opacity, int focused, FenceTokens.Colors colors, bool locked)
    {
        if (focused >= 0)
            opacity = 1;
        if (opacity == 0)
            return;
        for (int index = 0; index < layout.Count; index++)
        {
            float left = layout.Left(index);
            float x = left + layout.ButtonWidth / 2;
            const float y = FenceTokens.Header / 2;
            var color = colors.Text;
            color.a *= opacity;
            SetColor(color);
            if (focused == index)
            {
                var focus = Rounded(left + 1, FenceHeaderActions.Top + 1, left + layout.ButtonWidth - 1,
                    FenceHeaderActions.Top + FenceHeaderActions.Size - 1, FenceTokens.HighlightRadius);
                target->DrawRoundedRectangle(&focus, (ID2D1Brush*)brush, FenceTokens.Border, null);
            }
            if (index == 0)
            {
                float direction = collapsed ? -1 : 1;
                HeaderLine(x - 4, y + 2 * direction, x, y - 2 * direction);
                HeaderLine(x, y - 2 * direction, x + 4, y + 2 * direction);
            }
            else if (layout.Count == 5 && index == 1)
            {
                // Magnifying glass
                D2D1_ELLIPSE circle = new() { point = new D2D_POINT_2F { x = x - 2, y = y - 2 }, radiusX = 3, radiusY = 3 };
                target->DrawEllipse(&circle, (ID2D1Brush*)brush, 1.2f, null);
                HeaderLine(x, y, x + 5, y + 5);
            }
            else if (index == layout.Count - 3)
            {
                var body = Rect(x - 4, y - 1, x + 4, y + 5);
                target->DrawRectangle(&body, (ID2D1Brush*)brush, 1.3f, null);
                HeaderLine(x - 3, y - 1, x - 3, y - 5);
                HeaderLine(x - 3, y - 5, x + 3, y - 5);
                HeaderLine(x + 3, y - 5, x + 3, y - (locked ? 1 : 3));
            }
            else if (index == layout.Count - 2)
            {
                for (int line = -1; line <= 1; line++)
                {
                    HeaderLine(x - 5, y + line * 4, x - 3, y + line * 4);
                    HeaderLine(x - 1, y + line * 4, x + 5, y + line * 4);
                }
            }
            else
            {
                for (int line = -1; line <= 1; line++) HeaderLine(x - 5, y + line * 4, x + 5, y + line * 4);
            }
        }
    }

    private void HeaderLine(float x1, float y1, float x2, float y2) => target->DrawLine(
        new D2D_POINT_2F { x = x1, y = y1 }, new D2D_POINT_2F { x = x2, y = y2 }, (ID2D1Brush*)brush, 1.5f, null);
}
