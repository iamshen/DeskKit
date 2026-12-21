using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.Gdi;

namespace DeskKit.Host.Rendering;

public sealed class QuickSearchRenderer : IDisposable
{
    public const int Width = 640, Height = 460, BarHeight = 48, Radius = 12, InputSize = 16;
    private readonly FenceDrawing drawing = new(fenceFormats: false);
    private readonly FenceTokens.Colors colors = FenceTokens.Resolve(new FenceAppearance(), false);

    public uint Background => ColorRef(colors.Body);

    public uint Foreground => ColorRef(colors.Text);

    public void Draw(nint dc, int left, int top, int right, int bottom, uint dpi, string text, bool selected, bool searchIcon) =>
        drawing.DrawQuickSearch(dc, left, top, right, bottom, dpi, text, selected, colors, searchIcon);

    public void Dispose() => drawing.Dispose();

    private static uint ColorRef(D2D1_COLOR_F color) => (uint)(color.r * 255 + .5f) |
        (uint)(color.g * 255 + .5f) << 8 | (uint)(color.b * 255 + .5f) << 16;
}

internal sealed unsafe partial class FenceDrawing
{
    internal void DrawQuickSearch(nint dc, int left, int top, int right, int bottom, uint dpi, string text,
        bool selected, FenceTokens.Colors colors, bool searchIcon)
    {
        int width = right - left, height = bottom - top;
        if (width <= 0 || height <= 0)
            return;
        if (listText == null) listText = CreateFormat(westernFamily, 12, 400, false, false);
        Prepare(dc, width, height, dpi, preferHardware: false);
        RECT bounds = new() { left = left, top = top, right = right, bottom = bottom };
        target->BindDC(new HDC(dc), &bounds);
        float logicalWidth = width * 96f / dpi, logicalHeight = height * 96f / dpi;
        var background = colors.Body;
        background.a = 1;
        target->BeginDraw();
        try
        {
            target->Clear(&background);
            if (searchIcon)
            {
                SetColor(colors.Text);
                var circle = new D2D1_ELLIPSE { point = new D2D_POINT_2F { x = 9, y = 13 }, radiusX = 6, radiusY = 6 };
                target->DrawEllipse(&circle, (ID2D1Brush*)brush, 1.6f, null);
                HeaderLine(13, 17, 19, 23);
                return;
            }
            if (selected)
            {
                SetColor(colors.Selection);
                var outline = Rounded(0, 1, logicalWidth, logicalHeight - 1, FenceTokens.HighlightRadius);
                target->FillRoundedRectangle(&outline, (ID2D1Brush*)brush);
            }
            Text(text, listText, FenceTokens.Padding, 0, logicalWidth - 2 * FenceTokens.Padding,
                logicalHeight, colors.Text, false);
        }
        finally
        {
            try { target->EndDraw(null, null); }
            catch (COMException error) when (error.HResult == unchecked((int)0x8899000C))
            {
                ReleaseTarget();
                throw;
            }
        }
    }
}
