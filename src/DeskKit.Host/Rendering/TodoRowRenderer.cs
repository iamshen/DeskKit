using System.Runtime.InteropServices;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Direct2D;
using Windows.Win32.Graphics.Direct2D.Common;
using Windows.Win32.Graphics.Gdi;

namespace DeskKit.Host.Rendering;

public sealed class TodoRowRenderer : IDisposable
{
    private readonly WidgetRowDrawing rows = new();
    private FenceTokens.Colors? palette;

    public void Draw(nint dc, int left, int top, int right, int bottom, uint dpi, string text,
        bool completed, bool selected, int priority, string deadline = "")
    {
        if (right <= left || bottom <= top) return;
        var colors = palette ??= FenceTokens.Resolve(new FenceAppearance(), false);
        rows.Drawing.DrawTodoRow(dc, left, top, right, bottom, dpi, text, completed, selected, priority, deadline, in colors);
    }

    public void InvalidatePalette() => palette = null;
    public void Dispose() => rows.Dispose();
}

internal sealed unsafe partial class FenceDrawing
{
    internal void DrawTodoRow(nint dc, int left, int top, int right, int bottom, uint dpi, string text,
        bool completed, bool selected, int priority, string deadline, in FenceTokens.Colors colors)
    {
        int width = right - left, height = bottom - top;
        Prepare(dc, width, height, dpi, preferHardware: false);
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
            SetColor(accent);
            target->DrawRoundedRectangle(&check, (ID2D1Brush*)brush, 1.5f, null);
            if (completed)
            {
                target->DrawLine(new D2D_POINT_2F { x = 10, y = middle }, new D2D_POINT_2F { x = 14, y = middle + 3 }, (ID2D1Brush*)brush, 1.5f, null);
                target->DrawLine(new D2D_POINT_2F { x = 14, y = middle + 3 }, new D2D_POINT_2F { x = 20, y = middle - 4 }, (ID2D1Brush*)brush, 1.5f, null);
            }
            var foreground = colors.Text;
            if (completed) foreground.a = .55f;
            float deadlineWidth = deadline.Length == 0 ? 0 : Math.Min(logicalWidth / 2, 114);
            Text(text, listText, 32, 0, logicalWidth - 40 - deadlineWidth, logicalHeight, foreground, false, completed);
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
}
