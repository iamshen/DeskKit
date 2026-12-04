using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Dxgi.Common;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.Graphics.Imaging;
using Windows.Win32.UI.WindowsAndMessaging;

namespace DeskKit.Host.Rendering;

public readonly record struct FenceItem(string Name, string FullPath);

internal sealed unsafe partial class FenceDrawing : IDisposable
{
    private static readonly Guid Direct2D = new("06152247-6f50-465a-9245-118bfd3b6007");
    private static readonly Guid DirectWrite = new("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");
    private static readonly Guid WicClass = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
    private static readonly Guid WicFactory = new("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
    private static readonly Guid PremultipliedBgra = new("6fddc324-4e03-4bfe-b185-3d77768dc910");

    private readonly Func<string, SafeHandle?> loadIcon;
    private readonly Dictionary<string, nint> icons = new(StringComparer.OrdinalIgnoreCase);
    private readonly string chineseFamily;
    private readonly bool uninitializeOle;
    private ID2D1Factory* factory;
    private IDWriteFactory* write;
    private IWICImagingFactory* imaging;
    private IDWriteTextFormat* titleText;
    private IDWriteTextFormat* gridText;
    private IDWriteTextFormat* listText;
    private IDWriteTextFormat* expandedText;
    private ID2D1DCRenderTarget* target;
    private ID2D1SolidColorBrush* brush;
    private int surfaceWidth, surfaceHeight;
    private uint surfaceDpi;

    internal bool HardwareTarget { get; private set; }

    internal FenceDrawing(Func<string, SafeHandle?> loadIcon)
    {
        this.loadIcon = loadIcon;
        uninitializeOle = OleInitialize(0) >= 0;
        try
        {
            Guid iid = Direct2D;
            ID2D1Factory* d2d;
            PInvoke.D2D1CreateFactory(0, &iid, null, (void**)&d2d).ThrowOnFailure();
            factory = d2d;

            iid = DirectWrite;
            IDWriteFactory* writer;
            PInvoke.DWriteCreateFactory(0, &iid, (void**)&writer).ThrowOnFailure();
            write = writer;

            Guid cls = WicClass;
            iid = WicFactory;
            Marshal.ThrowExceptionForHR(CoCreateInstance(&cls, 0, 1, &iid, out nint imageFactory));
            imaging = (IWICImagingFactory*)imageFactory;

            string western = FindFamily("Segoe UI Variable", "Segoe UI Variable Text", "Segoe UI");
            chineseFamily = FindFamily("Microsoft YaHei UI", "Microsoft YaHei");
            titleText = CreateFormat(western, 13, 600, false, false);
            tabText = CreateFormat(western, 12, 500, false, true);
            gridText = CreateFormat(western, 12, 400, true, true);
            listText = CreateFormat(western, 12, 400, false, false);
            expandedText = CreateFormat(western, 12, 400, true, false, trim: false);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void Draw(nint dc, int pixelWidth, int pixelHeight, uint dpi, string title,
        IReadOnlyList<FenceItem> items, FenceAppearance appearance, bool list, bool collapsed, int firstRow, int hover, int selection, bool active,
        FenceTabStrip? tabs)
    {
        EnsureTarget(dc, pixelWidth, pixelHeight, dpi);
        var colors = FenceTokens.Resolve(appearance, active);
        float width = pixelWidth * 96f / dpi;
        float height = pixelHeight * 96f / dpi;
        target->BeginDraw();
        try
        {
            D2D1_COLOR_F transparent = default;
            target->Clear(&transparent);
            D2D1_ROUNDED_RECT outline = Rounded(0, 0, width, height, FenceTokens.Radius);
            float header = Math.Min(FenceTokens.Header, height);

            FillClipped(outline, Rect(0, header, width, height), colors.Body);
            FillClipped(outline, Rect(0, 0, width, header), colors.Title);
            if (colors.Border.a > 0)
            {
                float half = FenceTokens.Border / 2;
                outline.rect = Rect(half, half, width - half, height - half);
                SetColor(colors.Border);
                target->DrawRoundedRectangle(&outline, (ID2D1Brush*)brush, FenceTokens.Border, null);
            }

            if (colors.Title.a > 0)
                Text(title, titleText, FenceTokens.HeaderPadding, 0, width - FenceTokens.HeaderPadding * 2f, header, colors.Text, false);

            if (tabs is FenceTabStrip strip)
                DrawTabs(strip, colors);
            float contentTop = tabs.HasValue ? FenceTabStrip.Bottom : header;
            if (!collapsed && height > contentTop + FenceTokens.Padding)
                DrawItems(items, width, height, appearance, list, firstRow, hover, selection, colors, tabs.HasValue);
        }
        finally
        {
            try { target->EndDraw(null, null); }
            catch (COMException error) when (error.HResult == unchecked((int)0x8899000C)) // D2DERR_RECREATE_TARGET
            {
                ReleaseTarget();
                throw;
            }
        }
    }

    private void EnsureTarget(nint dc, int width, int height, uint dpi)
    {
        if (target == null)
        {
            D2D1_RENDER_TARGET_PROPERTIES props = new()
            {
                type = D2D1_RENDER_TARGET_TYPE.D2D1_RENDER_TARGET_TYPE_HARDWARE,
                pixelFormat = PixelFormat(),
                dpiX = dpi,
                dpiY = dpi
            };
            ID2D1DCRenderTarget* drawingTarget = null;
            try
            {
                factory->CreateDCRenderTarget(&props, &drawingTarget);
                HardwareTarget = true;
            }
            catch (COMException)
            {
                props.type = D2D1_RENDER_TARGET_TYPE.D2D1_RENDER_TARGET_TYPE_DEFAULT;
                factory->CreateDCRenderTarget(&props, &drawingTarget);
                HardwareTarget = false;
            }
            target = drawingTarget;
            ID2D1SolidColorBrush* solid;
            D2D1_COLOR_F transparent = default;
            target->CreateSolidColorBrush(&transparent, null, &solid);
            brush = solid;
        }

        if (surfaceWidth == width && surfaceHeight == height && surfaceDpi == dpi)
            return;

        RECT bounds = new() { right = width, bottom = height };
        target->BindDC(new HDC(dc), &bounds);
        target->SetDpi(dpi, dpi);
        target->SetTextAntialiasMode(D2D1_TEXT_ANTIALIAS_MODE.D2D1_TEXT_ANTIALIAS_MODE_GRAYSCALE);
        (surfaceWidth, surfaceHeight, surfaceDpi) = (width, height, dpi);
    }

    private void DrawItems(IReadOnlyList<FenceItem> items, float width, float height, FenceAppearance appearance,
        bool list, int firstRow, int hover, int selection, FenceTokens.Colors colors, bool tabbed)
    {
        var layout = new FenceCells(width, height, appearance.IconSize, list, tabbed);
        var clip = Rect(FenceTokens.Padding, layout.Top, width - FenceTokens.Padding, height - FenceTokens.Padding);
        target->PushAxisAlignedClip(&clip, D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_ALIASED);
        var visiblePaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        try
        {
            int first = firstRow * layout.Columns;
            int last = Math.Min(items.Count, first + layout.Columns * layout.VisibleRows);
            for (int index = first; index < last; index++)
            {
                FenceItem item = items[index];
                visiblePaths.Add(item.FullPath);
                (float x, float y) = layout.Origin(index - first);
                bool selected = index == selection;
                if (selected || index == hover)
                {
                    var backdrop = Rounded(x, y, x + layout.Width, y + layout.Height, FenceTokens.HighlightRadius);
                    D2D1_COLOR_F fill = colors.Selection;
                    if (!selected) fill.a *= .65f;
                    SetColor(fill);
                    target->FillRoundedRectangle(&backdrop, (ID2D1Brush*)brush);
                }

                float icon = layout.Icon;
                float iconX = list ? x : x + (layout.Width - icon) / 2;
                float iconY = y + (list ? (layout.Height - icon) / 2 : FenceTokens.Padding);
                ID2D1Bitmap* bitmap = Icon(item.FullPath);
                if (bitmap != null)
                {
                    var bounds = Rect(iconX, iconY, iconX + icon, iconY + icon);
                    target->DrawBitmap(bitmap, &bounds, 1, D2D1_BITMAP_INTERPOLATION_MODE.D2D1_BITMAP_INTERPOLATION_MODE_LINEAR, null);
                }

                if (selected)
                    continue;

                if (list)
                {
                    float labelX = x + icon + FenceTokens.Padding;
                    Text(item.Name, listText, labelX, y, x + layout.Width - labelX, layout.Height, colors.Text, true);
                }
                else
                {
                    float labelY = iconY + icon + FenceTokens.Padding / 2;
                    Text(item.Name, gridText, x, labelY, layout.Width, 30, colors.Text, true);
                }
            }

            if (selection >= first && selection < last)
            {
                (_, float rowY) = layout.Origin(selection - first);
                float labelY = list ? rowY : rowY + layout.Icon + FenceTokens.Padding * 1.5f;
                float availableHeight = clip.bottom - layout.Top;
                float labelX = list ? clip.left + layout.Icon + FenceTokens.Padding : clip.left;
                float labelWidth = clip.right - labelX;
                string name = items[selection].Name;
                float fullHeight = MeasureExpanded(name, labelWidth, availableHeight);
                if (fullHeight > 0)
                {
                    labelY = Math.Clamp(labelY, layout.Top, Math.Max(layout.Top, clip.bottom - fullHeight));
                    var highlight = Rounded(labelX, labelY, clip.right, labelY + fullHeight, FenceTokens.HighlightRadius);
                    SetColor(colors.Selection);
                    target->FillRoundedRectangle(&highlight, (ID2D1Brush*)brush);
                    Text(name, expandedText, labelX, labelY, labelWidth, fullHeight, colors.Text, true);
                }
            }
        }
        finally
        {
            target->PopAxisAlignedClip();
        }

        foreach (string path in icons.Keys.Where(path => !visiblePaths.Contains(path)).ToArray())
        {
            ((ID2D1Bitmap*)icons[path])->Release();
            icons.Remove(path);
        }
    }

    private ID2D1Bitmap* Icon(string path)
    {
        if (icons.TryGetValue(path, out nint kept))
            return (ID2D1Bitmap*)kept;

        using SafeHandle? icon = loadIcon(path);
        if (icon is null || icon.IsInvalid)
            return null;
        IWICBitmap* bitmap = null;
        IWICFormatConverter* convert = null;
        ID2D1Bitmap* nativeIcon = null;
        try
        {
            imaging->CreateBitmapFromHICON(new HICON(icon.DangerousGetHandle()), &bitmap);
            imaging->CreateFormatConverter(&convert);
            Guid format = PremultipliedBgra;
            convert->Initialize((IWICBitmapSource*)bitmap, &format, 0, null, 0, 0);
            var properties = new D2D1_BITMAP_PROPERTIES { pixelFormat = PixelFormat(), dpiX = 96, dpiY = 96 };
            target->CreateBitmapFromWicBitmap((IWICBitmapSource*)convert, &properties, &nativeIcon);
            icons[path] = (nint)nativeIcon;
            return nativeIcon;
        }
        catch (COMException)
        {
            if (nativeIcon != null) nativeIcon->Release();
            return null;
        }
        finally
        {
            if (convert != null) convert->Release();
            if (bitmap != null) bitmap->Release();
        }
    }

    private static D2D1_PIXEL_FORMAT PixelFormat() => new()
    {
        format = DXGI_FORMAT.DXGI_FORMAT_B8G8R8A8_UNORM,
        alphaMode = D2D1_ALPHA_MODE.D2D1_ALPHA_MODE_PREMULTIPLIED
    };

    private string FindFamily(params string[] names)
    {
        IDWriteFontCollection* fonts;
        write->GetSystemFontCollection(&fonts, false);
        try
        {
            foreach (string name in names)
            {
                BOOL exists;
                uint index;
                fixed (char* text = name)
                    fonts->FindFamilyName(new PCWSTR(text), &index, &exists);
                if (exists)
                    return name;
            }
        }
        finally { fonts->Release(); }
        return names[^1];
    }

    private IDWriteTextFormat* CreateFormat(string family, float size, int weight, bool wrap, bool center, bool trim = true)
    {
        IDWriteTextFormat* format = null;
        IDWriteInlineObject* ellipsis = null;
        try
        {
            fixed (char* text = family)
            fixed (char* locale = "zh-CN")
                write->CreateTextFormat(new PCWSTR(text), null, (DWRITE_FONT_WEIGHT)weight, 0,
                    DWRITE_FONT_STRETCH.DWRITE_FONT_STRETCH_NORMAL, size, new PCWSTR(locale), &format);
            format->SetWordWrapping(wrap ? 0 : DWRITE_WORD_WRAPPING.DWRITE_WORD_WRAPPING_NO_WRAP);
            format->SetTextAlignment(center ? DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_CENTER : 0);
            format->SetParagraphAlignment(center ? 0 : DWRITE_PARAGRAPH_ALIGNMENT.DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
            if (wrap)
                format->SetLineSpacing(DWRITE_LINE_SPACING_METHOD.DWRITE_LINE_SPACING_METHOD_UNIFORM, 15, 12);
            if (trim)
            {
                write->CreateEllipsisTrimmingSign(format, &ellipsis);
                var trimming = new DWRITE_TRIMMING { granularity = DWRITE_TRIMMING_GRANULARITY.DWRITE_TRIMMING_GRANULARITY_CHARACTER };
                format->SetTrimming(&trimming, ellipsis);
            }
            return format;
        }
        catch
        {
            if (format != null) format->Release();
            throw;
        }
        finally { if (ellipsis != null) ellipsis->Release(); }
    }

    private float MeasureExpanded(string text, float width, float height)
    {
        if (width <= 0 || height <= 0)
            return 0;
        IDWriteTextLayout* content;
        fixed (char* characters = text)
            write->CreateTextLayout(new PCWSTR(characters), (uint)text.Length, expandedText, width, height, &content);
        try
        {
            DWRITE_TEXT_METRICS metrics;
            content->GetMetrics(&metrics);
            return Math.Min(height, metrics.height);
        }
        finally { content->Release(); }
    }

    private void Text(string text, IDWriteTextFormat* format, float x, float y, float width, float height, D2D1_COLOR_F color, bool shadow)
    {
        if (width <= 0 || height <= 0 || text.Length == 0)
            return;
        IDWriteTextLayout* content = null;
        try
        {
            fixed (char* characters = text)
                write->CreateTextLayout(new PCWSTR(characters), (uint)text.Length, format, width, height, &content);
            fixed (char* family = chineseFamily)
            {
                int start = 0;
                while (start < text.Length)
                {
                    if (!Chinese(text[start]))
                    {
                        start++;
                        continue;
                    }
                    int end = start + 1;
                    while (end < text.Length && Chinese(text[end]))
                        end++;
                    content->SetFontFamilyName(new PCWSTR(family), new DWRITE_TEXT_RANGE { startPosition = (uint)start, length = (uint)(end - start) });
                    start = end;
                }
            }
            if (shadow)
            {
                SetColor(color.r > .5f ? FenceTokens.Color(0, .27f) : FenceTokens.Color(0xFFFFFF, .33f));
                target->DrawTextLayout(new D2D_POINT_2F { x = x + .5f, y = y + 1 }, content, (ID2D1Brush*)brush, D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_CLIP);
            }
            SetColor(color);
            target->DrawTextLayout(new D2D_POINT_2F { x = x, y = y }, content, (ID2D1Brush*)brush, D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_CLIP);
        }
        finally { if (content != null) content->Release(); }
    }

    private static bool Chinese(char value) => value is >= '\u2e80' and <= '\u9fff' or >= '\uf900' and <= '\ufaff';

    private void FillClipped(D2D1_ROUNDED_RECT outline, D2D_RECT_F clip, D2D1_COLOR_F color)
    {
        if (color.a <= 0 || clip.bottom <= clip.top)
            return;
        target->PushAxisAlignedClip(&clip, D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_ALIASED);
        SetColor(color);
        target->FillRoundedRectangle(&outline, (ID2D1Brush*)brush);
        target->PopAxisAlignedClip();
    }

    private void SetColor(D2D1_COLOR_F color) => brush->SetColor(&color);

    private static D2D_RECT_F Rect(float left, float top, float right, float bottom) =>
        new() { left = left, top = top, right = right, bottom = bottom };

    private static D2D1_ROUNDED_RECT Rounded(float left, float top, float right, float bottom, float radius) =>
        new() { rect = Rect(left, top, right, bottom), radiusX = radius, radiusY = radius };

    private void ReleaseTarget()
    {
        foreach (nint icon in icons.Values)
            ((ID2D1Bitmap*)icon)->Release();
        icons.Clear();
        if (brush != null) brush->Release();
        if (target != null) target->Release();
        brush = null;
        target = null;
        (surfaceWidth, surfaceHeight, surfaceDpi) = (0, 0, 0);
    }

    public void Dispose()
    {
        ReleaseTarget();
        if (titleText != null) titleText->Release();
        if (gridText != null) gridText->Release();
        if (listText != null) listText->Release();
        if (tabText != null) tabText->Release();
        if (expandedText != null) expandedText->Release();
        if (imaging != null) imaging->Release();
        if (write != null) write->Release();
        if (factory != null) factory->Release();
        if (uninitializeOle) OleUninitialize();
    }

    [DllImport("ole32")] private static extern int CoCreateInstance(Guid* clsid, nint outer, uint context, Guid* iid, out nint instance);
    [DllImport("ole32")] private static extern int OleInitialize(nint reserved);
    [DllImport("ole32")] private static extern void OleUninitialize();
}
