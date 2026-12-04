using System.Runtime.InteropServices;
using DeskKit.Core.Notes;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Com;

namespace DeskKit.Host.Rendering;

public readonly record struct NoteChecklistBounds(int Left, int Top, int Right, int Bottom);

public sealed class NoteBody : IDisposable
{
    private FenceDrawing? drawing;

    public (int ContentHeight, int Offset) Draw(nint dc, int width, int height, uint dpi, NoteColors colors,
        NoteMarkup markup, int fontSize, int offset, bool dark, List<NoteChecklistBounds> checklistBounds)
    {
        if (width <= 0 || height <= 0)
            return (0, 0);
        return (drawing ??= new(fenceFormats: false)).DrawNoteBody(dc, width, height, dpi, colors, markup, fontSize, offset, dark,
            checklistBounds);
    }

    public void Dispose() => drawing?.Dispose();
}

internal sealed unsafe partial class FenceDrawing
{
    internal (int ContentHeight, int Offset) DrawNoteBody(nint dc, int width, int height, uint dpi, NoteColors colors,
        NoteMarkup markup, int fontSize, int offset, bool dark, List<NoteChecklistBounds> checklistBounds)
    {
        Prepare(dc, width, height, dpi, preferHardware: false);
        RECT bounds = new() { right = width, bottom = height };
        target->BindDC(new HDC(dc), &bounds);
        var backdrop = FenceTokens.Color(colors.Body, 1);
        int contentHeight = 0;
        IDWriteTextFormat* format = null;
        IDWriteTextLayout* layout = null;
        try
        {
            if (markup.Text.Length > 0)
            {
                format = CreateFormat(westernFamily, fontSize, 400, true, false, trim: false, uniformLineSpacing: false);
                format->SetParagraphAlignment(DWRITE_PARAGRAPH_ALIGNMENT.DWRITE_PARAGRAPH_ALIGNMENT_NEAR);
                fixed (char* text = markup.Text)
                    write->CreateTextLayout(new PCWSTR(text), (uint)markup.Text.Length, format, width * 96f / dpi, float.MaxValue, &layout);
                ApplyChineseFamily(layout, markup.Text);
                foreach (NoteTextRange style in markup.Ranges)
                {
                    DWRITE_TEXT_RANGE range = new() { startPosition = (uint)style.Start, length = (uint)style.Length };
                    if ((style.Emphasis & NoteEmphasis.Bold) != 0)
                        layout->SetFontWeight(DWRITE_FONT_WEIGHT.DWRITE_FONT_WEIGHT_BOLD, range);
                    if ((style.Emphasis & NoteEmphasis.Italic) != 0)
                        layout->SetFontStyle(DWRITE_FONT_STYLE.DWRITE_FONT_STYLE_ITALIC, range);
                    if ((style.Emphasis & NoteEmphasis.Strike) != 0)
                        layout->SetStrikethrough(true, range);
                    if (style.Foreground is uint foreground)
                        ApplyNoteForeground(layout, range, NoteColors.ResolveForeground(foreground, dark));
                }
                DWRITE_TEXT_METRICS metrics;
                layout->GetMetrics(&metrics);
                contentHeight = (int)Math.Ceiling(metrics.height * dpi / 96);
                float scale = dpi / 96f;
                foreach (NoteChecklistItem item in markup.Checklist)
                {
                    checklistBounds.Add(ChecklistBounds(layout, item.TextPosition, scale));
                }
            }

            offset = Math.Clamp(offset, 0, Math.Max(0, contentHeight - height));
            target->BeginDraw();
            try
            {
                target->Clear(&backdrop);
                if (layout != null)
                {
                    var clip = Rect(0, 0, width * 96f / dpi, height * 96f / dpi);
                    target->PushAxisAlignedClip(&clip, D2D1_ANTIALIAS_MODE.D2D1_ANTIALIAS_MODE_ALIASED);
                    try
                    {
                        float top = -offset * 96f / dpi;
                        DrawNoteHighlights(layout, markup.Ranges, top, NoteColors.Resolve(NoteColorPresets.WarmYellow, dark).Header);
                        SetColor(FenceTokens.Color(colors.Text, 1));
                        target->DrawTextLayout(new D2D_POINT_2F { y = top }, layout,
                            (ID2D1Brush*)brush, D2D1_DRAW_TEXT_OPTIONS.D2D1_DRAW_TEXT_OPTIONS_NONE);
                    }
                    finally { target->PopAxisAlignedClip(); }
                }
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
            return (contentHeight, offset);
        }
        finally
        {
            if (layout != null) layout->Release();
            if (format != null) format->Release();
        }
    }

    private static NoteChecklistBounds ChecklistBounds(IDWriteTextLayout* layout, int position, float scale)
    {
        DWRITE_HIT_TEST_METRICS hit = default;
        float x, y;
        try { layout->HitTestTextPosition((uint)position, false, &x, &y, &hit); }
        catch (COMException error)
        {
            System.Diagnostics.Debug.WriteLine(error);
            return default;
        }
        if (hit.width <= 0 || hit.height <= 0)
            return default;
        return new((int)Math.Floor(hit.left * scale), (int)Math.Floor(hit.top * scale),
            (int)Math.Ceiling((hit.left + hit.width) * scale), (int)Math.Ceiling((hit.top + hit.height) * scale));
    }

    private void ApplyNoteForeground(IDWriteTextLayout* layout, DWRITE_TEXT_RANGE range, uint rgb)
    {
        D2D1_COLOR_F color = FenceTokens.Color(rgb, 1);
        ID2D1SolidColorBrush* effect = null;
        target->CreateSolidColorBrush(&color, null, &effect);
        try { layout->SetDrawingEffect((IUnknown*)effect, range); }
        finally { effect->Release(); }
    }

    private void DrawNoteHighlights(IDWriteTextLayout* layout, IReadOnlyList<NoteTextRange> ranges, float top, uint rgb)
    {
        const int BufferTooSmall = unchecked((int)0x8007007A);
        const int InitialCapacity = 16;
        DWRITE_HIT_TEST_METRICS* initial = stackalloc DWRITE_HIT_TEST_METRICS[InitialCapacity];
        SetColor(FenceTokens.Color(rgb, 1));
        foreach (NoteTextRange range in ranges)
        {
            if (!range.Highlight) continue;
            uint count = 0;
            try
            {
                layout->HitTestTextRange((uint)range.Start, (uint)range.Length, 0, top, initial, InitialCapacity, &count);
                FillNoteHighlight(new(initial, (int)count));
            }
            catch (Exception error) when (error.HResult == BufferTooSmall && count > InitialCapacity)
            {
                var expanded = new DWRITE_HIT_TEST_METRICS[count];
                fixed (DWRITE_HIT_TEST_METRICS* metrics = expanded)
                    layout->HitTestTextRange((uint)range.Start, (uint)range.Length, 0, top, metrics, count, &count);
                FillNoteHighlight(expanded.AsSpan(0, (int)count));
            }
        }
    }

    private void FillNoteHighlight(ReadOnlySpan<DWRITE_HIT_TEST_METRICS> rectangles)
    {
        foreach (DWRITE_HIT_TEST_METRICS item in rectangles)
        {
            if (item.width <= 0 || item.height <= 0) continue;
            var bounds = Rect(item.left, item.top, item.left + item.width, item.top + item.height);
            target->FillRectangle(&bounds, (ID2D1Brush*)brush);
        }
    }
}
