using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.DirectWrite;

namespace DeskKit.Host.Rendering;

internal sealed unsafe partial class FenceDrawing
{
    private IDWriteTextFormat* tabText;

    private void DrawTabs(FenceTabStrip strip, FenceTokens.Colors colors)
    {
        if (strip.SlotWidth <= 0)
            return;
        for (int slot = 0; slot < strip.Visible; slot++)
        {
            int index = strip.First + slot;
            float left = FenceTokens.Padding + slot * strip.SlotWidth;
            float right = left + strip.SlotWidth;
            if (index == strip.Active)
            {
                var selected = Rounded(left, FenceTabStrip.Top, right, FenceTabStrip.Bottom, FenceTokens.HighlightRadius);
                SetColor(colors.Selection);
                target->FillRoundedRectangle(&selected, (ID2D1Brush*)brush);
                var underline = Rect(left + FenceTokens.Padding, FenceTabStrip.Bottom - FenceTokens.Border,
                    right - FenceTokens.Padding, FenceTabStrip.Bottom);
                if (underline.right > underline.left)
                {
                    SetColor(colors.Text);
                    target->FillRectangle(&underline, (ID2D1Brush*)brush);
                }
            }
            Text(DesktopFenceWindow.TabName(strip.Tabs[index]), tabText, left + FenceTokens.Padding, FenceTabStrip.Top,
                strip.SlotWidth - 2 * FenceTokens.Padding, FenceTabStrip.Bottom - FenceTabStrip.Top, colors.Text, false);
        }
    }
}
