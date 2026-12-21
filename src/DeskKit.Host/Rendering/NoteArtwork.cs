using System.Runtime.InteropServices;
using DeskKit.Core.Notes;
using Microsoft.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.Graphics.Imaging;

namespace DeskKit.Host.Rendering;

public readonly record struct NoteColors(uint Body, uint Header, uint Text)
{
    public static bool UsesDarkTheme => Registry.GetValue(
        @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1) is 0;

    public static uint ResolveForeground(uint source, bool dark)
    {
        foreach (string preset in NoteColorPresets.All)
        {
            if (source == Resolve(preset, false).Text || source == Resolve(preset, true).Text)
                return Resolve(preset, dark).Text;
        }
        return source;
    }

    public static NoteColors Resolve(string preset, bool dark) => (preset, dark) switch
    {
        (NoteColorPresets.MintGreen, false) => new(0xECFDF5, 0xA7F3D0, 0x1C3D31),
        (NoteColorPresets.MintGreen, true) => new(0x182922, 0x1F513E, 0xD1FAE5),
        (NoteColorPresets.SkyBlue, false) => new(0xEFF6FF, 0xBFDBFE, 0x1E3454),
        (NoteColorPresets.SkyBlue, true) => new(0x182334, 0x1E3F6B, 0xDBEAFE),
        (NoteColorPresets.CherryPink, false) => new(0xFDF2F8, 0xFBCFE8, 0x4C2238),
        (NoteColorPresets.CherryPink, true) => new(0x2E1B26, 0x66294A, 0xFCE7F3),
        (NoteColorPresets.Lavender, false) => new(0xF5F3FF, 0xDDD6FE, 0x332559),
        (NoteColorPresets.Lavender, true) => new(0x231E33, 0x463573, 0xEDE9FE),
        (NoteColorPresets.Monochrome, false) => new(0xFFFFFF, 0xE5E7EB, 0x1F2937),
        (NoteColorPresets.Monochrome, true) => new(0x202227, 0x32363E, 0xE5E7EB),
        (_, true) => new(0x2B2618, 0x5C4D1F, 0xFEF3C7),
        _ => new(0xFFFBEB, 0xFDE68A, 0x3F341D)
    };
}

public sealed record NotePicture(int Width, int Height, byte[] Bgra)
{
    // Match the preview to the viewport and retain no original-sized pixel buffer.
    public static NotePicture Read(string path, int maxWidth, int maxHeight) =>
        Read(path, maxWidth, maxHeight, out _);

    internal static unsafe NotePicture Read(string path, int maxWidth, int maxHeight, out System.Drawing.Size originalSize)
    {
        Marshal.ThrowExceptionForHR(CoInitializeEx(0, 2));
        try { return Decode(path, maxWidth, maxHeight, out originalSize); }
        finally { CoUninitialize(); }
    }

    private static unsafe NotePicture Decode(string path, int maxWidth, int maxHeight, out System.Drawing.Size originalSize)
    {
        Guid clsid = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
        Guid iid = new("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
        Guid bgra = new("6fddc324-4e03-4bfe-b185-3d77768dc90f");
        Marshal.ThrowExceptionForHR(CoCreateInstance(&clsid, 0, 1, &iid, out nint instance));
        var factory = (IWICImagingFactory*)instance;
        IWICBitmapDecoder* decoder = null;
        IWICBitmapFrameDecode* frame = null;
        IWICBitmapScaler* scaler = null;
        IWICFormatConverter* converter = null;
        try
        {
            fixed (char* source = path)
                decoder = factory->CreateDecoderFromFilename(new PCWSTR(source), null, GENERIC_ACCESS_RIGHTS.GENERIC_READ,
                    WICDecodeOptions.WICDecodeMetadataCacheOnDemand);
            decoder->GetFrame(0, &frame);
            uint width, height;
            frame->GetSize(&width, &height);
            originalSize = new(checked((int)width), checked((int)height));
            double scale = Math.Min(1d, Math.Min(Math.Clamp(maxWidth, 1, 2048) / (double)width,
                Math.Clamp(maxHeight, 1, 2048) / (double)height));
            uint scaledWidth = Math.Max(1u, (uint)(width * scale)), scaledHeight = Math.Max(1u, (uint)(height * scale));
            var scaled = (IWICBitmapSource*)frame;
            if (width != scaledWidth || height != scaledHeight)
            {
                factory->CreateBitmapScaler(&scaler);
                scaler->Initialize(scaled, scaledWidth, scaledHeight, WICBitmapInterpolationMode.WICBitmapInterpolationModeFant);
                scaled = (IWICBitmapSource*)scaler;
            }
            factory->CreateFormatConverter(&converter);
            converter->Initialize(scaled, &bgra, 0, null, 0, 0);
            byte[] pixels = new byte[checked(scaledWidth * scaledHeight * 4)];
            fixed (byte* data = pixels)
                converter->CopyPixels(null, scaledWidth * 4, (uint)pixels.Length, data);
            return new((int)scaledWidth, (int)scaledHeight, pixels);
        }
        finally
        {
            if (converter != null) converter->Release();
            if (scaler != null) scaler->Release();
            if (frame != null) frame->Release();
            if (decoder != null) decoder->Release();
            factory->Release();
        }
    }

    [DllImport("ole32")]
    private static extern unsafe int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, out nint instance);
    [DllImport("ole32")] private static extern int CoInitializeEx(nint reserved, uint mode);
    [DllImport("ole32")] private static extern void CoUninitialize();
}

public sealed class NoteHeader : IDisposable
{
    private FenceDrawing? drawing;

    public void Draw(nint dc, int width, int height, uint dpi, uint color)
    {
        if (width > 0 && height > 0)
            (drawing ??= new(drawText: false)).DrawNoteHeader(dc, width, height, dpi, color);
    }

    public void DrawAction(nint dc, int width, int height, uint dpi, NoteColors colors, int action, bool selected, bool focused)
    {
        if (width > 0 && height > 0)
            (drawing ??= new(drawText: false)).DrawNoteAction(dc, width, height, dpi, colors, action, selected, focused);
    }

    public void Dispose() => drawing?.Dispose();
}

internal sealed unsafe partial class FenceDrawing
{
    internal void DrawNoteAction(nint dc, int width, int height, uint dpi, NoteColors colors, int action, bool selected, bool focused)
    {
        Prepare(dc, width, height, dpi);
        RECT bounds = new() { right = width, bottom = height };
        target->BindDC(new HDC(dc), &bounds);
        var background = FenceTokens.Color(colors.Header, 1);
        float w = width * 96f / dpi, h = height * 96f / dpi, x = w / 2, y = h / 2;
        target->BeginDraw();
        try
        {
            target->Clear(&background);
            if (selected)
            {
                var highlight = Rounded(2, 2, w - 2, h - 2, 4);
                SetColor(FenceTokens.Color(colors.Body, 1));
                target->FillRoundedRectangle(&highlight, (ID2D1Brush*)brush);
            }
            SetColor(FenceTokens.Color(colors.Text, 1));
            if (action == 0)
            {
                Line(x - 6, y, x + 6, y);
                Line(x, y - 6, x, y + 6);
            }
            else if (action == 1)
            {
                Line(x - 4, y - 5, x + 4, y - 5);
                Line(x - 3, y - 5, x - 3, y + 1);
                Line(x + 3, y - 5, x + 3, y + 1);
                Line(x - 5, y + 1, x + 5, y + 1);
                Line(x, y + 1, x, y + 7);
            }
            else if (action == 3)
            {
                Line(x - 4, y - 4, x + 4, y + 4);
                Line(x + 4, y - 4, x - 4, y + 4);
            }
            else
            {
                Line(x - 6, y - 4, x + 6, y - 4);
                Line(x - 6, y, x + 6, y);
                Line(x - 6, y + 4, x + 6, y + 4);
            }
            if (focused)
            {
                var focus = Rect(1, 1, w - 1, h - 1);
                target->DrawRectangle(&focus, (ID2D1Brush*)brush, 1, null);
            }
            void Line(float x1, float y1, float x2, float y2) => target->DrawLine(new D2D_POINT_2F { x = x1, y = y1 },
                new D2D_POINT_2F { x = x2, y = y2 }, (ID2D1Brush*)brush, 1, null);
        }
        finally { var result = target->EndDraw(null, null); if (result.Failed) ReleaseTarget(); }
    }

    internal void DrawNoteHeader(nint dc, int width, int height, uint dpi, uint color)
    {
        Prepare(dc, width, height, dpi);
        RECT bounds = new() { right = width, bottom = height };
        target->BindDC(new HDC(dc), &bounds);
        D2D1_COLOR_F fill = FenceTokens.Color(color, 1);
        target->BeginDraw();
        target->Clear(&fill);
        try { target->EndDraw(null, null); }
        catch (COMException error) when (error.HResult == unchecked((int)0x8899000C))
        {
            ReleaseTarget();
            throw;
        }
    }
}
