using System.Runtime.InteropServices;
using System.ComponentModel;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Dxgi.Common;
using Windows.Win32.Graphics.Gdi;

namespace DeskKit.Host.Rendering;

public readonly record struct FenceItem(string Name, string FullPath, FileAttributes Attributes, long Length, DateTime LastWriteTimeUtc);

internal sealed unsafe partial class FenceDrawing : IDisposable
{
    private static readonly Guid Direct2D = new("06152247-6f50-465a-9245-118bfd3b6007");
    private static readonly Guid DirectWrite = new("b859ee5a-d838-4b5b-a2e8-1adc7d93db48");

    private readonly Dictionary<FenceItem, nint> icons = new();
    private readonly string chineseFamily = string.Empty;
    private readonly string westernFamily = string.Empty;
    private nint d2dLibrary, writeLibrary;
    private ID2D1Factory* factory;
    private IDWriteFactory* write;
    private IDWriteTextFormat* titleText;
    private IDWriteTextFormat* gridText;
    private IDWriteTextFormat* listText;
    private IDWriteTextFormat* expandedText;
    private ID2D1DCRenderTarget* target;
    private ID2D1SolidColorBrush* brush;
    private int surfaceWidth, surfaceHeight;
    private uint surfaceDpi;

    internal bool HardwareTarget { get; private set; }

    internal FenceDrawing(bool drawText = true, bool fenceFormats = true, int textSize = 12, string fontFamily = "default",
        bool widgetFormats = false)
    {
        try
        {
            Guid iid = Direct2D;
            ID2D1Factory* d2d;
            d2dLibrary = LoadSystemLibrary("d2d1.dll");
            var createD2d = (delegate* unmanaged[Stdcall]<int, Guid*, void*, void**, int>)FindExport(d2dLibrary, "D2D1CreateFactory");
            Marshal.ThrowExceptionForHR(createD2d(0, &iid, null, (void**)&d2d));
            factory = d2d;

            if (!drawText)
                return;

            iid = DirectWrite;
            IDWriteFactory* writer;
            writeLibrary = LoadSystemLibrary("dwrite.dll");
            var createWrite = (delegate* unmanaged[Stdcall]<DWRITE_FACTORY_TYPE, Guid*, void**, int>)FindExport(writeLibrary, "DWriteCreateFactory");
            Marshal.ThrowExceptionForHR(createWrite(DWRITE_FACTORY_TYPE.DWRITE_FACTORY_TYPE_ISOLATED, &iid, (void**)&writer));
            write = writer;

            chineseFamily = FindFamily("Microsoft YaHei UI", "Microsoft YaHei");
            westernFamily = fontFamily switch
            {
                "Microsoft YaHei UI" => chineseFamily,
                "Consolas" => FindFamily("Consolas", "Courier New"),
                _ => FindFamily("Segoe UI Variable", "Segoe UI Variable Text", "Segoe UI")
            };
            if (widgetFormats || fenceFormats)
            {
                gridText = CreateFormat(westernFamily, textSize, 400, true, true);
                listText = CreateFormat(westernFamily, textSize, 400, false, false);
            }
            if (!fenceFormats)
                return;
            titleText = CreateFormat(westernFamily, textSize + 1, 600, false, false);
            tabText = CreateFormat(westernFamily, textSize, 500, false, true);
            expandedText = CreateFormat(westernFamily, textSize, 400, true, false, trim: false);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal void Draw(int pixelWidth, int pixelHeight, uint dpi, string title,
        IReadOnlyList<FenceItem> items, FenceAppearance appearance, FenceIconCache iconPixels,
        bool list, bool collapsed, float scroll, int hover, int selection, bool active,
        FenceTabStrip? tabs, FenceRollup.Side edgeStrip,
        (FenceBackdrop Frame, int Left, int Top)? backdrop, bool hasHeaderActions, float headerOpacity, int headerFocus, bool iconsOnly = false, int headerCount = 0, bool locked = false, int category = -1, int categoryFocus = -1)
    {
        var colors = FenceTokens.Resolve(appearance, active);
        if (iconsOnly)
            colors = colors with { Body = default, Title = default, Border = default };
        float width = pixelWidth * 96f / dpi;
        float height = pixelHeight * 96f / dpi;
        target->BeginDraw();
        try
        {
            D2D1_COLOR_F transparent = default;
            target->Clear(&transparent);
            D2D1_ROUNDED_RECT outline = Rounded(0, 0, width, height, Math.Min(appearance.CornerRadius, Math.Min(width, height) / 2));
            float header = Math.Min(FenceTokens.Header, height);
            if (backdrop is { } material)
                DrawBackdrop(outline, material.Frame, material.Left, material.Top, dpi);

            FillClipped(outline, Rect(0, header, width, height), colors.Body);
            FillClipped(outline, Rect(0, 0, width, header), colors.Title);
            if (colors.Border.a > 0)
            {
                float half = FenceTokens.Border / 2;
                outline.rect = Rect(half, half, width - half, height - half);
                SetColor(colors.Border);
                target->DrawRoundedRectangle(&outline, (ID2D1Brush*)brush, FenceTokens.Border, null);
            }

            var actions = new FenceHeaderActions(width, headerCount);
            bool drawActions = hasHeaderActions && actions.ButtonWidth >= FenceHeaderActions.MinimumWidth && edgeStrip == FenceRollup.Side.None;
            float titleRight = drawActions ? actions.Left(0) : width - FenceTokens.HeaderPadding;
            if (!iconsOnly && titleRight > FenceTokens.HeaderPadding)
                Text(title, titleText, FenceTokens.HeaderPadding, 0, titleRight - FenceTokens.HeaderPadding, header, colors.Text, true);
            if (drawActions)
                DrawHeaderActions(actions, collapsed, headerOpacity, headerFocus, colors, locked);

            if (tabs is FenceTabStrip strip)
                DrawTabs(strip, colors);
            float contentTop = tabs.HasValue ? FenceTabStrip.Bottom : header;
            if (category >= 0 && contentTop + DesktopFenceWindow.CategoryHeight <= height)
            {
                DrawCategories(width, contentTop, category, categoryFocus, colors,
                    DesktopFenceWindow.CompactCategoryLayout(width, appearance.TextSize));
                contentTop += DesktopFenceWindow.CategoryHeight;
            }
            if (!collapsed && height > contentTop + FenceTokens.Padding)
                DrawItems(items, width, height, appearance, iconPixels, list, scroll, hover, selection, colors, tabs.HasValue, active, iconsOnly, category >= 0);
            if (edgeStrip != FenceRollup.Side.None)
                DrawEdgeStrip(edgeStrip, width, height, appearance);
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

    private void DrawCategories(float width, float top, int selected, int focused, FenceTokens.Colors colors, bool compact)
    {
        const float underlineHeight = 2;
        int count = compact ? 1 : DesktopFenceWindow.CategoryNames.Length;
        float part = width / count;
        for (int index = 0; index < count; index++)
        {
            float left = part * index, right = part * (index + 1);
            float bottom = top + DesktopFenceWindow.CategoryHeight;
            if (compact || index == selected)
            {
                var fill = Rect(left, top, right, bottom);
                SetColor(colors.Selection);
                target->FillRectangle(&fill, (ID2D1Brush*)brush);
                var underline = Rect(left + 4, bottom - underlineHeight, right - 4, bottom);
                SetColor(colors.Text);
                target->FillRectangle(&underline, (ID2D1Brush*)brush);
            }
            if (compact ? focused >= 0 : index == focused)
            {
                var focus = Rect(left + 1, top + 1, right - 1, bottom - 1);
                SetColor(colors.Text);
                target->DrawRectangle(&focus, (ID2D1Brush*)brush, FenceTokens.Border, null);
            }
            Text(DesktopFenceWindow.CategoryNames[compact ? selected : index], tabText, left + 2, top,
                part - 4 - (compact ? DesktopFenceWindow.CategoryHeight : 0),
                DesktopFenceWindow.CategoryHeight - underlineHeight, colors.Text, true);
            if (compact)
            {
                SetColor(colors.Text);
                float x = right - FenceTokens.HeaderPadding;
                float y = top + (DesktopFenceWindow.CategoryHeight - underlineHeight) / 2;
                HeaderLine(x - 4, y - 2, x, y + 2);
                HeaderLine(x, y + 2, x + 4, y - 2);
            }
        }
    }

    private void DrawEdgeStrip(FenceRollup.Side side, float width, float height, FenceAppearance appearance)
    {
        float stripWidth = Math.Min(width, FenceTokens.EdgeStrip);
        var bounds = side switch
        {
            FenceRollup.Side.Left => Rect(0, 0, stripWidth, height),
            FenceRollup.Side.Right => Rect(width - stripWidth, 0, width, height),
            _ => Rect(0, 0, width, Math.Min(height, FenceTokens.EdgeStrip))
        };
        SetColor(FenceTokens.Resolve(appearance with { Opacity = null }, false).Title);
        target->FillRectangle(&bounds, (ID2D1Brush*)brush);
    }

    internal void Prepare(nint dc, int width, int height, uint dpi)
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
            // Hint fence glyphs to the pixel grid without changing DirectWrite wrapping or hit geometry.
            if (titleText != null)
            {
                IDWriteRenderingParams* defaults;
                write->CreateRenderingParams(&defaults);
                try
                {
                    IDWriteRenderingParams* tuned;
                    write->CreateCustomRenderingParams(defaults->GetGamma(), defaults->GetEnhancedContrast(), 0,
                        DWRITE_PIXEL_GEOMETRY.DWRITE_PIXEL_GEOMETRY_FLAT,
                        DWRITE_RENDERING_MODE.DWRITE_RENDERING_MODE_GDI_NATURAL, &tuned);
                    target->SetTextRenderingParams(tuned);
                    tuned->Release();
                }
                finally { defaults->Release(); }
            }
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
        FenceIconCache iconPixels, bool list, float scroll, int hover, int selection, FenceTokens.Colors colors, bool tabbed, bool active, bool iconsOnly, bool categories)
    {
        var layout = new FenceCells(width, height, appearance.IconSize, list, tabbed, appearance.TextSize, appearance.GridSpacing, categories);
        var clip = Rect(FenceTokens.Padding, layout.Top, width - FenceTokens.Padding, height - FenceTokens.Padding);
        target->PushAxisAlignedClip(&clip, D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_ALIASED);
        try
        {
            float partial = scroll % layout.RowStride;
            int first = (int)(scroll / layout.RowStride) * layout.Columns;
            int last = Math.Min(items.Count, first + layout.Columns * (layout.VisibleRows + (partial > 0 ? 1 : 0)));
            for (int index = first; index < last; index++)
            {
                FenceItem item = items[index];
                (float x, float y) = layout.Origin(index - first);
                y -= partial;
                bool selected = index == selection;
                if (selected || index == hover || iconsOnly)
                {
                    var backdrop = Rounded(x, y, x + layout.Width, y + layout.Height, FenceTokens.HighlightRadius);
                    D2D1_COLOR_F fill = colors.Selection;
                    // Layered windows pass completely transparent pixels through to Explorer.
                    if (!selected) fill.a = index == hover ? fill.a * .65f : 1f / 255;
                    SetColor(fill);
                    target->FillRoundedRectangle(&backdrop, (ID2D1Brush*)brush);
                }

                float icon = layout.Icon;
                float iconX = list ? x : x + (layout.Width - icon) / 2;
                float iconY = y + (list ? (layout.Height - icon) / 2 : FenceTokens.Padding);
                ID2D1Bitmap* bitmap = Icon(item, iconPixels.Visible);
                if (bitmap != null)
                {
                    var bounds = Rect(iconX, iconY, iconX + icon, iconY + icon);
                    target->DrawBitmap(bitmap, &bounds, 1, D2D1_BITMAP_INTERPOLATION_MODE.D2D1_BITMAP_INTERPOLATION_MODE_LINEAR, null);
                }

                if (list)
                {
                    float labelX = x + icon + FenceTokens.Padding;
                    float labelWidth = x + layout.Width - labelX;
                    float timestampWidth = ListMetadataWidth(labelWidth);
                    if (timestampWidth > 0)
                    {
                        DateTime changed = item.LastWriteTimeUtc.ToLocalTime();
                        bool startsGroup = index == first || changed.Date != items[index - 1].LastWriteTimeUtc.ToLocalTime().Date;
                        float metadataX = x + layout.Width - timestampWidth;
                        if (startsGroup)
                            Text(changed.ToString("yyyy-MM-dd"), listText, metadataX, y, timestampWidth, layout.Height / 2, colors.Text, true);
                        Text(changed.ToString("HH:mm"), listText, metadataX, y + layout.Height / 2, timestampWidth, layout.Height / 2, colors.Text, true);
                        labelWidth -= timestampWidth;
                    }
                    if (!selected)
                        Text(item.Name, listText, labelX, y, labelWidth, layout.Height, colors.Text, true);
                }
                else if (!selected)
                {
                    float labelY = iconY + icon + FenceTokens.Padding / 2;
                    Text(item.Name, gridText, x, labelY, layout.Width, appearance.TextSize * 2.5f, colors.Text, true);
                }
            }

            if (selection >= first && selection < last)
            {
                (float cellX, float rowY) = layout.Origin(selection - first);
                rowY -= partial;
                float labelY = list ? rowY : rowY + layout.Icon + FenceTokens.Padding * 1.5f;
                float availableHeight = clip.bottom - layout.Top;
                float labelX = list ? cellX + layout.Icon + FenceTokens.Padding : cellX;
                float labelWidth = cellX + layout.Width - labelX;
                if (list)
                    labelWidth -= ListMetadataWidth(labelWidth);
                expandedText->SetTextAlignment(list
                    ? DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_LEADING
                    : DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_CENTER);
                string name = items[selection].Name;
                float fullHeight = MeasureExpanded(name, labelWidth, availableHeight);
                if (fullHeight > 0)
                {
                    if (list && fullHeight <= layout.Height)
                    {
                        // Keep a short selected name aligned with its unchanged metadata.
                        Text(name, expandedText, labelX, rowY, labelWidth, layout.Height, colors.Text, true);
                    }
                    else
                    {
                        labelY = Math.Clamp(labelY, layout.Top, Math.Max(layout.Top, clip.bottom - fullHeight));
                        if (list || labelY < rowY || labelY + fullHeight > rowY + layout.Height)
                        {
                            var highlight = Rounded(labelX, labelY, labelX + labelWidth, labelY + fullHeight, FenceTokens.HighlightRadius);
                            SetColor(colors.Selection);
                            target->FillRoundedRectangle(&highlight, (ID2D1Brush*)brush);
                        }
                        Text(name, expandedText, labelX, labelY, labelWidth, fullHeight, colors.Text, true);
                    }
                }
            }
            float maximum = layout.MaximumScroll(items.Count, height);
            float viewport = clip.bottom - clip.top;
            if (active && maximum > 0 && viewport > 0)
            {
                float thumb = Math.Clamp(viewport * viewport / (viewport + maximum), Math.Min(12, viewport), viewport);
                float y = clip.top + (viewport - thumb) * scroll / maximum;
                var bar = Rounded(clip.right - 3, y, clip.right, y + thumb, 1.5f);
                var color = colors.Text;
                color.a *= .5f;
                SetColor(color);
                target->FillRoundedRectangle(&bar, (ID2D1Brush*)brush);
            }
        }
        finally
        {
            target->PopAxisAlignedClip();
        }

        foreach (FenceItem stale in icons.Keys.Where(item => !iconPixels.Visible.ContainsKey(item)).ToArray())
        {
            ((ID2D1Bitmap*)icons[stale])->Release();
            icons.Remove(stale);
        }
    }

    internal static float ListMetadataWidth(float labelWidth) => labelWidth >= 150 ? 70 : 0;

    private ID2D1Bitmap* Icon(FenceItem item, IReadOnlyDictionary<FenceItem, FenceIconPixels?> pixels)
    {
        if (icons.TryGetValue(item, out nint kept))
            return (ID2D1Bitmap*)kept;
        if (!pixels.TryGetValue(item, out var icon) || icon is null)
            return null;

        var properties = new D2D1_BITMAP_PROPERTIES { pixelFormat = PixelFormat(), dpiX = 96, dpiY = 96 };
        var size = new D2D_SIZE_U { width = icon.Width, height = icon.Height };
        ID2D1Bitmap* bitmap;
        fixed (byte* data = icon.Bgra)
            target->CreateBitmap(size, data, icon.Width * 4, &properties, &bitmap);
        icons[item] = (nint)bitmap;
        return bitmap;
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

    private IDWriteTextFormat* CreateFormat(string family, float size, int weight, bool wrap, bool center, bool trim = true,
        bool uniformLineSpacing = true)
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
            // Only wrapping grid captions start at the top. Single-line tabs center on both axes.
            format->SetParagraphAlignment(wrap && center ? 0 : DWRITE_PARAGRAPH_ALIGNMENT.DWRITE_PARAGRAPH_ALIGNMENT_CENTER);
            if (wrap && uniformLineSpacing)
                format->SetLineSpacing(DWRITE_LINE_SPACING_METHOD.DWRITE_LINE_SPACING_METHOD_UNIFORM, size * 1.25f, size);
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
            ApplyChineseFamily(content, text);
            DWRITE_TEXT_METRICS metrics;
            content->GetMetrics(&metrics);
            return Math.Min(height, metrics.height);
        }
        finally { content->Release(); }
    }

    private void Text(string text, IDWriteTextFormat* format, float x, float y, float width, float height, D2D1_COLOR_F color, bool shadow, bool completed = false)
    {
        if (width <= 0 || height <= 0 || text.Length == 0)
            return;
        IDWriteTextLayout* content = null;
        try
        {
            fixed (char* characters = text)
                write->CreateTextLayout(new PCWSTR(characters), (uint)text.Length, format, width, height, &content);
            ApplyChineseFamily(content, text);
            if (completed)
                content->SetStrikethrough(true, new DWRITE_TEXT_RANGE { length = (uint)text.Length });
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

    private void ApplyChineseFamily(IDWriteTextLayout* content, string text)
    {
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

    private void InvalidateIcons()
    {
        foreach (nint icon in icons.Values)
            ((ID2D1Bitmap*)icon)->Release();
        icons.Clear();
    }

    private void ReleaseTarget()
    {
        InvalidateIcons();
        ReleaseBackdrop();
        if (brush != null) brush->Release();
        if (target != null) target->Release();
        brush = null;
        target = null;
        (surfaceWidth, surfaceHeight, surfaceDpi) = (0, 0, 0);
    }

    public void Dispose()
    {
        ReleaseTarget();
        if (dayNumber != null) dayNumber->Release();
        if (todoBody != null) todoBody->Release();
        if (titleText != null) titleText->Release();
        if (gridText != null) gridText->Release();
        if (listText != null) listText->Release();
        if (tabText != null) tabText->Release();
        if (expandedText != null) expandedText->Release();
        if (write != null) write->Release();
        if (factory != null) factory->Release();
        if (writeLibrary != 0) FreeLibrary(writeLibrary);
        if (d2dLibrary != 0) FreeLibrary(d2dLibrary);
    }

    private static nint LoadSystemLibrary(string name)
    {
        nint library = LoadLibraryExW(name, 0, 0x00000800); // LOAD_LIBRARY_SEARCH_SYSTEM32
        return library != 0 ? library : throw new Win32Exception();
    }

    private static nint FindExport(nint library, string name)
    {
        nint address = GetProcAddress(library, name);
        return address != 0 ? address : throw new Win32Exception();
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint LoadLibraryExW(string name, nint file, uint flags);
    [DllImport("kernel32", CharSet = CharSet.Ansi, ExactSpelling = true, SetLastError = true)]
    private static extern nint GetProcAddress(nint library, string name);
    [DllImport("kernel32", ExactSpelling = true)] private static extern bool FreeLibrary(nint library);

}
