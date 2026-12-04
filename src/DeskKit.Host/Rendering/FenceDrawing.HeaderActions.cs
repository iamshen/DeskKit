using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;

namespace DeskKit.Host.Rendering;

internal readonly record struct FenceHeaderActions(float Width)
{
    internal const float Size = 24;
    internal const float Top = (FenceTokens.Header - Size) / 2;
    internal float ButtonWidth => Math.Clamp((Width - 2 * FenceTokens.HeaderPadding) / 2, 0, Size);
    internal float Left(int index) => Width - FenceTokens.HeaderPadding - (2 - index) * ButtonWidth;
}

internal sealed unsafe partial class FenceDrawing
{
    private void DrawHeaderActions(FenceHeaderActions layout, bool collapsed, float opacity, int focused, FenceTokens.Colors colors)
    {
        for (int index = 0; index < 2; index++)
        {
            if (opacity == 0 && focused != index)
                continue;
            float left = layout.Left(index);
            float x = left + layout.ButtonWidth / 2;
            const float y = FenceTokens.Header / 2;
            var color = colors.Text;
            color.a *= focused == index ? 1 : opacity;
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
            else
            {
                HeaderLine(x - 5, y - 3, x + 5, y - 3);
                HeaderLine(x - 5, y + 3, x + 5, y + 3);
                HeaderLine(x - 2, y - 5, x - 2, y - 1);
                HeaderLine(x + 2, y + 1, x + 2, y + 5);
            }
        }
    }

    private void HeaderLine(float x1, float y1, float x2, float y2) => target->DrawLine(
        new D2D_POINT_2F { x = x1, y = y1 }, new D2D_POINT_2F { x = x2, y = y2 }, (ID2D1Brush*)brush, 1.5f, null);
}
