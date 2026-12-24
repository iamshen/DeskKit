using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.Gdi;

namespace DeskKit.Host.Rendering;

public sealed class CalendarCellRenderer : IDisposable
{
    private readonly WidgetRowDrawing rows = new();
    private FenceTokens.Colors? palette;

    public void Draw(nint dc, int width, int height, uint dpi, string day, string lunar,
        bool today, bool selected, bool adjacent, string holiday)
    {
        if (width <= 0 || height <= 0) return;
        var colors = palette ??= FenceTokens.Resolve(new FenceAppearance(), false);
        rows.Drawing.DrawCalendarCell(dc, width, height, dpi, day, lunar, today, selected, adjacent, holiday, in colors);
    }

    public void DrawGift(nint dc, int width, int height, uint dpi, bool pressed)
    {
        if (width <= 0 || height <= 0) return;
        var colors = palette ??= FenceTokens.Resolve(new FenceAppearance(), false);
        rows.Drawing.DrawCalendarGift(dc, width, height, dpi, pressed, in colors);
    }

    public void InvalidatePalette() => palette = null;
    public void Dispose() => rows.Dispose();
}

internal sealed unsafe partial class FenceDrawing
{
    private void CalendarGiftIcon(float x, float y)
    {
        var lid = Rect(x - 7, y - 3, x + 7, y);
        var box = Rect(x - 6, y, x + 6, y + 7);
        target->DrawRectangle(&lid, (ID2D1Brush*)brush, 1.5f, null);
        target->DrawRectangle(&box, (ID2D1Brush*)brush, 1.5f, null);
        HeaderLine(x, y - 3, x, y + 7);
        for (int side = -1; side <= 1; side += 2)
        {
            D2D1_ELLIPSE loop = new() { point = new() { x = x + side * 2.5f, y = y - 5 }, radiusX = 2.5f, radiusY = 2 };
            target->DrawEllipse(&loop, (ID2D1Brush*)brush, 1.5f, null);
        }
    }

    internal void DrawCalendarGift(nint dc, int width, int height, uint dpi, bool pressed, in FenceTokens.Colors colors)
    {
        Prepare(dc, width, height, dpi);
        RECT bounds = new() { right = width, bottom = height };
        target->BindDC(new HDC(dc), &bounds);
        var background = pressed ? colors.Selection : colors.Body;
        background.a = 1;
        target->BeginDraw();
        target->Clear(&background);
        SetColor(colors.Text);
        CalendarGiftIcon(width * 48f / dpi, height * 48f / dpi);
        if (target->EndDraw(null, null).Failed) ReleaseTarget();
    }

    internal void DrawCalendarCell(nint dc, int width, int height, uint dpi, string day, string lunar,
        bool today, bool selected, bool adjacent, string holiday, in FenceTokens.Colors colors)
    {
        Prepare(dc, width, height, dpi);
        RECT bounds = new() { right = width, bottom = height };
        target->BindDC(new HDC(dc), &bounds);
        var background = colors.Body;
        background.a = 1;
        float w = width * 96f / dpi, h = height * 96f / dpi;
        target->BeginDraw();
        target->Clear(&background);
        if (selected)
        {
            var area = Rounded(1, 1, w - 1, h - 1, 4);
            SetColor(colors.Selection);
            target->FillRoundedRectangle(&area, (ID2D1Brush*)brush);
        }
        if (today)
        {
            D2D1_ELLIPSE ring = new() { point = new() { x = w / 2, y = h * .3f }, radiusX = 10, radiusY = 10 };
            var accent = colors.Selection;
            accent.a = 1;
            SetColor(accent);
            target->DrawEllipse(&ring, (ID2D1Brush*)brush, 1.5f, null);
        }
        var foreground = colors.Text;
        if (adjacent) foreground.a = .5f;
        Text(day, gridText, 0, 0, w, h * .6f, foreground, false);
        foreground.a = .5f;
        Text(lunar, gridText, 0, h * .53f, w, h * .47f, foreground, false);
        if (holiday.Length != 0)
        {
            var badge = FenceTokens.Color(holiday == "休" ? 0x10B981u : 0xEF4444u, 1);
            Text(holiday, gridText, w - 15, 0, 15, h * .52f, badge, false);
        }
        var result = target->EndDraw(null, null);
        if (result.Failed) ReleaseTarget();
    }
}
