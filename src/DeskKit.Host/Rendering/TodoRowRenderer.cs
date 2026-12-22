using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.DirectWrite;
using Windows.Win32.Graphics.Gdi;

namespace DeskKit.Host.Rendering;

public sealed class TodoRowRenderer : IDisposable
{
    private readonly WidgetRowDrawing rows = new();
    private FenceTokens.Colors? palette;

    public void Draw(nint dc, int left, int top, int right, int bottom, uint dpi, string text,
        bool completed, bool selected, int priority, string deadline = "", bool desktop = false)
    {
        if (right <= left || bottom <= top) return;
        var colors = desktop ? DesktopColors : palette ??= FenceTokens.Resolve(new FenceAppearance(), false);
        rows.Drawing.DrawTodoRow(dc, left, top, right, bottom, dpi, text, completed, selected, priority, deadline, desktop, in colors);
    }

    private static FenceTokens.Colors DesktopColors => FenceTokens.Resolve(new FenceAppearance(FenceTheme.Desktop), false)
        with { Body = FenceTokens.Color(0x181A1F, 1) };

    public void InvalidatePalette() => palette = null;
    public void Dispose() => rows.Dispose();

    public void DrawControl(nint dc, int left, int top, int right, int bottom, uint dpi, string text,
        bool button, bool combo, bool highlighted, bool focused, bool disabled, bool title, bool add)
    {
        if (right <= left || bottom <= top) return;
        var colors = DesktopColors;
        rows.Drawing.DrawTodoControl(dc, left, top, right, bottom, dpi, text, button, combo, highlighted, focused, disabled, title, add, colors);
    }
}

internal sealed unsafe partial class FenceDrawing
{
    internal void DrawTodoControl(nint dc, int left, int top, int right, int bottom, uint dpi, string text,
        bool button, bool combo, bool highlighted, bool focused, bool disabled, bool title, bool add, in FenceTokens.Colors colors)
    {
        int width = right - left, height = bottom - top;
        Prepare(dc, width, height, dpi);
        RECT bounds = new() { left = left, top = top, right = right, bottom = bottom };
        target->BindDC(new HDC(dc), &bounds);
        float w = width * 96f / dpi, h = height * 96f / dpi;
        var background = colors.Body;
        background.a = 1;
        target->BeginDraw();
        try
        {
            target->Clear(&background);
            if (add)
            {
                var circle = new D2D1_ELLIPSE { point = new() { x = w / 2, y = h / 2 }, radiusX = 15, radiusY = 15 };
                SetColor(FenceTokens.Color(highlighted ? 0x2563EBu : 0x3B82F6u, 1));
                target->FillEllipse(&circle, (ID2D1Brush*)brush);
                SetColor(colors.Text);
                target->DrawLine(new D2D_POINT_2F { x = w / 2 - 7, y = h / 2 }, new D2D_POINT_2F { x = w / 2 + 7, y = h / 2 }, (ID2D1Brush*)brush, 1.5f, null);
                target->DrawLine(new D2D_POINT_2F { x = w / 2, y = h / 2 - 7 }, new D2D_POINT_2F { x = w / 2, y = h / 2 + 7 }, (ID2D1Brush*)brush, 1.5f, null);
                if (focused) target->DrawEllipse(&circle, (ID2D1Brush*)brush, 1, null);
                return;
            }
            if (highlighted && w > 2 && h > 2)
            {
                var fill = Rounded(1, 1, w - 1, h - 1, 3);
                SetColor(colors.Selection);
                target->FillRoundedRectangle(&fill, (ID2D1Brush*)brush);
            }
            if (focused && w > 2 && h > 2)
            {
                var outline = Rounded(.5f, .5f, w - .5f, h - .5f, 3);
                var border = colors.Text;
                SetColor(border);
                target->DrawRoundedRectangle(&outline, (ID2D1Brush*)brush, 1, null);
            }
            var foreground = colors.Text;
            if (disabled) foreground.a = .45f;
            float padding = combo ? 8 : button ? 4 : 0;
            if (combo) listText->SetTextAlignment(DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_TRAILING);
            else if (button) listText->SetTextAlignment(DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_CENTER);
            if (title && titleText == null) titleText = CreateFormat(westernFamily, 16, 600, false, false);
            try { Text(text, title ? titleText : listText, padding, 0, w - 2 * padding - (combo ? 16 : 0), h, foreground, false); }
            finally { if (button || combo) listText->SetTextAlignment(DWRITE_TEXT_ALIGNMENT.DWRITE_TEXT_ALIGNMENT_LEADING); }
            if (combo && w >= 24)
            {
                float x = w - 12, y = h / 2;
                SetColor(foreground);
                target->DrawLine(new D2D_POINT_2F { x = x - 4, y = y - 2 }, new D2D_POINT_2F { x = x, y = y + 2 }, (ID2D1Brush*)brush, 1, null);
                target->DrawLine(new D2D_POINT_2F { x = x, y = y + 2 }, new D2D_POINT_2F { x = x + 4, y = y - 2 }, (ID2D1Brush*)brush, 1, null);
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
    }

    private IDWriteTextFormat* todoBody;

    internal void DrawTodoRow(nint dc, int left, int top, int right, int bottom, uint dpi, string text,
        bool completed, bool selected, int priority, string deadline, bool desktop, in FenceTokens.Colors colors)
    {
        int width = right - left, height = bottom - top;
        Prepare(dc, width, height, dpi);
        RECT bounds = new() { left = left, top = top, right = right, bottom = bottom };
        target->BindDC(new HDC(dc), &bounds);
        float logicalHeight = height * 96f / dpi;
        float logicalWidth = width * 96f / dpi;
        var background = colors.Body;
        background.a = 1;
        target->BeginDraw();
        try
        {
            target->Clear(&background);
            if (selected)
            {
                var row = Rect(0, 0, logicalWidth, logicalHeight);
                SetColor(colors.Selection);
                target->FillRectangle(&row, (ID2D1Brush*)brush);
            }
            float middle = logicalHeight / 2;
            var check = Rounded(8, middle - 7, 22, middle + 7, 3);
            var accent = FenceTokens.Color(completed ? 0x10B981u : priority switch { 3 => 0xEF4444u, 2 => 0xF59E0Bu, _ => 0x6B7280u }, 1);
            if (priority is not (2 or 3) && !completed && desktop) accent = colors.Text;
            SetColor(accent);
            target->DrawRoundedRectangle(&check, (ID2D1Brush*)brush, 1.5f, null);
            if (completed)
            {
                target->DrawLine(new D2D_POINT_2F { x = 10, y = middle }, new D2D_POINT_2F { x = 14, y = middle + 3 }, (ID2D1Brush*)brush, 1.5f, null);
                target->DrawLine(new D2D_POINT_2F { x = 14, y = middle + 3 }, new D2D_POINT_2F { x = 20, y = middle - 4 }, (ID2D1Brush*)brush, 1.5f, null);
            }
            var foreground = colors.Text;
            if (completed) foreground.a = .55f;
            if (priority is 2 or 3)
            {
                // Use the existing gap between the checkbox and title for the priority mark.
                // Its shape remains distinguishable if the checkbox colors are indistinguishable.
                SetColor(foreground);
                DrawPriorityMark(priority == 3 ? 25.5f : 27, middle);
                if (priority == 3) DrawPriorityMark(28.5f, middle);
            }
            float deadlineWidth = deadline.Length == 0 ? 0 : Math.Min(logicalWidth / 2, 114);
            if (todoBody == null) todoBody = CreateFormat(westernFamily, 14, 400, false, false);
            Text(text, todoBody, 32, 0, logicalWidth - 40 - deadlineWidth, logicalHeight, foreground, false, completed);
            if (deadlineWidth > 0)
                Text(deadline, listText, logicalWidth - deadlineWidth, 0, deadlineWidth - 8, logicalHeight, foreground, false);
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

    private void DrawPriorityMark(float x, float middle)
    {
        target->DrawLine(new D2D_POINT_2F { x = x, y = middle - 4 }, new D2D_POINT_2F { x = x, y = middle + 1 }, (ID2D1Brush*)brush, 1.25f, null);
        var dot = new D2D1_ELLIPSE { point = new() { x = x, y = middle + 3.5f }, radiusX = .75f, radiusY = .75f };
        target->FillEllipse(&dot, (ID2D1Brush*)brush);
    }
}
