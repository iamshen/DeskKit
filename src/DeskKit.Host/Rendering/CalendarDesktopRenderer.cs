using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace DeskKit.Host.Rendering;

public enum CalendarElementKind { Text, Button, Day, Clock, ListRow, Gift }

public readonly record struct CalendarElement(Rectangle Bounds, string Text, CalendarElementKind Kind = CalendarElementKind.Text,
    string Subtitle = "", string Holiday = "", bool Selected = false, bool Today = false, bool Dimmed = false, bool Focused = false);

public sealed unsafe class CalendarDesktopRenderer : IDisposable
{
    private readonly FenceDrawing drawing = new(fenceFormats: false, widgetFormats: true);

    public void Present(nint window, int width, int height, uint dpi, IReadOnlyList<CalendarElement> elements)
    {
        nint dc = CreateCompatibleDC(0);
        if (dc == 0) throw new Win32Exception();
        nint bitmap = 0, previous = 0;
        try
        {
            BitmapHeader header = new() { Size = (uint)sizeof(BitmapHeader), Width = width, Height = -height, Planes = 1, Bits = 32 };
            bitmap = CreateDIBSection(dc, in header, 0, out _, 0, 0);
            if (bitmap == 0) throw new Win32Exception();
            previous = SelectObject(dc, bitmap);
            if (previous == 0 || previous == -1) throw new Win32Exception();
            drawing.Prepare(dc, width, height, dpi);
            drawing.DrawCalendarSurface(dc, width, height, dpi, elements);
            NativeSize size = new(width, height);
            NativePoint source = default;
            Blend blend = new() { Alpha = 255, Format = 1 };
            if (!UpdateLayeredWindow(window, 0, 0, in size, dc, in source, 0, in blend, 2)) throw new Win32Exception();
        }
        finally
        {
            drawing.ReleaseCalendarFrame();
            if (previous != 0 && previous != -1) SelectObject(dc, previous);
            if (bitmap != 0) DeleteObject(bitmap);
            DeleteDC(dc);
        }
    }

    public void Dispose() => drawing.Dispose();

    [StructLayout(LayoutKind.Sequential)] private struct BitmapHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, Bits;
        public uint Compression, ImageSize;
        public int XPels, YPels;
        public uint Colors, Important;
    }
    [StructLayout(LayoutKind.Sequential)] private readonly record struct NativeSize(int Width, int Height);
    [StructLayout(LayoutKind.Sequential)] private struct NativePoint { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Blend { public byte Operation, Flags, Alpha, Format; }
    [DllImport("gdi32", SetLastError = true)] private static extern nint CreateCompatibleDC(nint dc);
    [DllImport("gdi32", SetLastError = true)] private static extern nint CreateDIBSection(nint dc, in BitmapHeader info, uint usage, out nint pixels, nint section, uint offset);
    [DllImport("gdi32")] private static extern nint SelectObject(nint dc, nint value);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint value);
    [DllImport("gdi32")] private static extern bool DeleteDC(nint dc);
    [DllImport("user32", SetLastError = true)] private static extern bool UpdateLayeredWindow(nint window, nint destination, nint point,
        in NativeSize size, nint sourceDc, in NativePoint source, uint key, in Blend blend, uint flags);
}

internal sealed unsafe partial class FenceDrawing
{
    private IDWriteTextFormat* dayNumber;

    internal void ReleaseCalendarFrame() => ReleaseTarget();

    internal void DrawCalendarSurface(nint dc, int width, int height, uint dpi, IReadOnlyList<CalendarElement> elements)
    {
        RECT pixelBounds = new() { right = width, bottom = height };
        target->BindDC(new HDC(dc), &pixelBounds);
        var colors = FenceTokens.Resolve(new FenceAppearance(FenceTheme.Desktop), false);
        float scale = 96f / dpi, w = width * scale, h = height * scale;
        // Calendar controls are single lines. Wrapped file captions use another drawing instance.
        gridText->SetWordWrapping(DWRITE_WORD_WRAPPING.DWRITE_WORD_WRAPPING_NO_WRAP);
        gridText->SetTextAlignment(DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_CENTER);
        gridText->SetParagraphAlignment(DWRITE_PARAGRAPH_ALIGNMENT.DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
        if (dayNumber == null) dayNumber = CreateFormat(westernFamily, 14, 600, false, true);
        IDWriteTextFormat* clock = CreateFormat(westernFamily, 42, 400, false, false);
        target->BeginDraw();
        try
        {
            D2D1_COLOR_F clear = default;
            target->Clear(&clear);
            var outline = Rounded(0, 0, w, h, 0);
            FillClipped(outline, Rect(0, 0, w, h), colors.Body);
            var border = Rect(.5f, .5f, w - .5f, h - .5f);
            SetColor(colors.Border);
            target->DrawRectangle(&border, (ID2D1Brush*)brush, 1, null);
            foreach (var element in elements)
            {
                float x = element.Bounds.X * scale, y = element.Bounds.Y * scale;
                float ew = element.Bounds.Width * scale, eh = element.Bounds.Height * scale;
                if (ew <= 0 || eh <= 0) continue;
                if (element.Selected)
                {
                    var fill = Rounded(x + 1, y + 1, x + ew - 1, y + eh - 1, 4);
                    SetColor(colors.Selection);
                    target->FillRoundedRectangle(&fill, (ID2D1Brush*)brush);
                }
                float dateTop = y + (eh - 42) / 2; // Center 20 DIP date + 6 DIP gap + 16 DIP lunar text.
                if (element.Today)
                {
                    var ring = new D2D1_ELLIPSE { point = new() { x = x + ew / 2, y = dateTop + 10 }, radiusX = 9, radiusY = 9 };
                    const float ringStroke = 1.5f;
                    // A translucent desktop can expose wallpaper of the same color as the blue ring.
                    // Keep its inner edge and date spacing, adding the existing 1 DIP border outside it.
                    var contrastRing = ring;
                    contrastRing.radiusX += (ringStroke + FenceTokens.Border) / 2;
                    contrastRing.radiusY += (ringStroke + FenceTokens.Border) / 2;
                    SetColor(colors.Text);
                    target->DrawEllipse(&contrastRing, (ID2D1Brush*)brush, FenceTokens.Border, null);
                    SetColor(FenceTokens.Color(0x3B82F6, 1));
                    target->DrawEllipse(&ring, (ID2D1Brush*)brush, ringStroke, null);
                }
                if (element.Focused)
                {
                    var focus = Rect(x + 1, y + 1, x + ew - 1, y + eh - 1);
                    SetColor(colors.Text);
                    target->DrawRectangle(&focus, (ID2D1Brush*)brush, 1, null);
                }
                var foreground = colors.Text;
                if (element.Dimmed) foreground.a = .5f;
                if (element.Kind == CalendarElementKind.Day)
                {
                    Text(element.Text, dayNumber, x, dateTop, ew, 20, foreground, true);
                    foreground.a = .5f;
                    Text(element.Subtitle, gridText, x, dateTop + 26, ew, 16, foreground, true);
                    if (element.Holiday.Length != 0)
                        Text(element.Holiday, gridText, x + ew - 13, dateTop, 13, 20,
                            FenceTokens.Color(element.Holiday == "休" ? 0x10B981u : 0xEF4444u, 1), true);
                }
                else if (element.Kind == CalendarElementKind.Gift)
                {
                    SetColor(foreground);
                    CalendarGiftIcon(x + ew / 2, y + eh / 2);
                }
                else
                {
                    var format = element.Kind switch { CalendarElementKind.Clock => clock, CalendarElementKind.ListRow => listText, _ => gridText };
                    if (element.Kind == CalendarElementKind.Text)
                        gridText->SetTextAlignment(DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_LEADING);
                    Text(element.Text, format, x, y, ew, eh, foreground, true);
                    if (element.Kind == CalendarElementKind.Text)
                        gridText->SetTextAlignment(DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_CENTER);
                }
            }
        }
        finally
        {
            clock->Release();
            var result = target->EndDraw(null, null);
            if (result.Failed) ReleaseTarget();
        }
    }
}
