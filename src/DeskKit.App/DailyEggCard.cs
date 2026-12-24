using System.ComponentModel;
using System.Drawing;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed unsafe partial class DailyEggCard(DateOnly date, string fact, string stamp)
{
    [ThreadStatic] private static DailyEggCard? active;
    private DailyEggRenderer? renderer;
    private WidgetDrawingIdle drawingIdle;
    private readonly nint[] actions = new nint[3];
    private nint window;
    private long started;
    private string copyLabel = "复制冷知识";

    internal static void Show(nint owner, DateOnly date, string fact, string stamp)
    {
        Close();
        GetCursorPos(out Point cursor);
        var monitors = FenceMonitors.Read();
        var display = monitors.FirstOrDefault(m => m.WorkBounds.Contains(cursor), monitors[0]);
        Rectangle work = display.WorkBounds;
        int width = (int)Math.Round(DailyEggRenderer.Width * display.Display.DpiScale);
        int height = (int)Math.Round(DailyEggRenderer.Height * display.Display.DpiScale);
        var card = new DailyEggCard(date, fact, stamp);
        active = card;
        try
        {
            nint hwnd = card.window = CreateWindowExW(0x80, "STATIC", "今日彩蛋", 0x80000100,
                work.Left + (work.Width - width) / 2, work.Top + (work.Height - height) / 2, width, height,
                // A desktop calendar is a child of Explorer. Do not give Explorer ownership of the card.
                GetAncestor(owner, 2) == owner ? owner : 0, 0, 0, 0);
            if (hwnd == 0 || !SetWindowSubclass(hwnd, &Proc, 0, 0)) throw new Win32Exception();
            int rounding = 2;
            DwmSetWindowAttribute(hwnd, 33, &rounding, sizeof(int));
            // Native buttons supply names, focus and activation. The parent paints the whole sheet in one pass.
            string[] labels = [$"盖章，{stamp}", $"复制冷知识，{date:yyyy年M月d日}，{fact}", "关闭"];
            for (int i = 0; i < labels.Length; i++)
            {
                nint button = card.actions[i] = CreateWindowExW(0, "BUTTON", labels[i], 0x5001000B,
                    0, 0, 0, 0, hwnd, i + 1, 0, 0);
                if (button == 0 || !SetWindowSubclass(button, &Proc, (nuint)i + 1, 0)) throw new Win32Exception();
            }
            card.Layout(GetDpiForWindow(hwnd));
            ShowWindow(hwnd, 5);
            SetForegroundWindow(hwnd);
            SetFocus(card.actions[0]);
        }
        catch
        {
            if (card.window != 0) DestroyWindow(card.window);
            if (active == card) card.Release();
            throw;
        }
    }

    internal static void Close()
    {
        if (active is { } card) DestroyWindow(card.window);
    }

    private void Release()
    {
        active = null;
        renderer?.Dispose();
    }

    private void Layout(uint dpi)
    {
        int Px(int dip) => (int)Math.Round(dip * dpi / 96d);
        SetWindowPos(actions[0], 0, Px(207), Px(73), Px(104), Px(104), 20);
        SetWindowPos(actions[1], 0, Px(26), Px(326), Px(312), Px(36), 20);
        SetWindowPos(actions[2], 0, Px(318), Px(8), Px(36), Px(36), 20);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint Proc(nint hwnd, uint message, nuint key, nint data, nuint id, nuint unused)
    {
        if (active is not { } card) return DefSubclassProc(hwnd, message, key, data);
        try
        {
            if (message == 0x14) return 1; // WM_ERASEBKGND
            if (message == 0x100)
            {
                if (key == 27) { DestroyWindow(card.window); return 0; }
                if (key == 9)
                {
                    SetFocus(card.actions[((int)id + (GetKeyState(16) < 0 ? 1 : 0)) % 3]);
                    return 0;
                }
                if (key == 13 || (key == 'C' && GetKeyState(17) < 0))
                {
                    if (((long)data & (1 << 30)) == 0) card.Activate(key == 13 ? (int)id : 2);
                    return 0;
                }
            }
            if (id != 0)
            {
                if (message is 7 or 8) InvalidateRect(card.window, 0, false);
                if (message == 0x20) { SetCursor(LoadCursorW(0, 32649)); return 1; }
                return DefSubclassProc(hwnd, message, key, data);
            }
            switch (message)
            {
                case 0x84: // Allow moving the sheet by its header, excluding the close button.
                    Point point = new((short)data, (short)(data >> 16));
                    ScreenToClient(hwnd, ref point);
                    uint dpi = GetDpiForWindow(hwnd);
                    if (point.Y < 52 * dpi / 96 && point.X < 318 * dpi / 96) return 2;
                    return 1;
                case 0xF:
                    BeginPaint(hwnd, out Paint paint);
                    try { card.Draw(paint.Dc); }
                    finally { EndPaint(hwnd, ref paint); }
                    return 0;
                case 0x318: card.Draw((nint)key); return 0; // WM_PRINTCLIENT
                case 0x2B: return 1; // WM_DRAWITEM
                case 0x111 when key is >= 1 and <= 3: card.Activate((int)key); return 0;
                case 0x113 when key == WidgetDrawingIdle.Timer:
                    if (card.drawingIdle.ShouldRelease(hwnd))
                    {
                        card.renderer?.Dispose();
                        card.renderer = null;
                        IdleMemory.OptimizeDefaultHeap();
                    }
                    return 0;
                case 0x113 when key == 1:
                    if (Environment.TickCount64 - card.started >= 560) KillTimer(hwnd, 1);
                    InvalidateRect(hwnd, 0, false);
                    return 0;
                case 0x2E0:
                    var rect = *(Rect*)data;
                    SetWindowPos(hwnd, 0, rect.Left, rect.Top, rect.Right - rect.Left, rect.Bottom - rect.Top, 20);
                    card.Layout((uint)key & 65535);
                    InvalidateRect(hwnd, 0, false);
                    return 0;
                case 0x82: card.Release(); break;
            }
        }
        catch (Exception error) when (TodoPanel.IsOperationError(error))
        {
            DestroyWindow(card.window);
            return 0;
        }
        return DefSubclassProc(hwnd, message, key, data);
    }

    private void Draw(nint dc)
    {
        GetClientRect(window, out Rect rect);
        float progress = started == 0 ? 1 : Math.Min(1, (Environment.TickCount64 - started) / 560f);
        drawingIdle.Mark(window);
        (renderer ??= new()).Draw(dc, rect.Right, rect.Bottom, GetDpiForWindow(window), date, fact, stamp,
            Array.IndexOf(actions, GetFocus()) + 1, copyLabel, progress);
    }

    private void Activate(int id)
    {
        switch (id)
        {
            case 1: started = SetTimer(window, 1, 16, 0) == 0 ? 0 : Environment.TickCount64; break;
            case 2: copyLabel = Copy() ? "已复制" : "复制失败，点击重试"; break;
            case 3: DestroyWindow(window); return;
        }
        InvalidateRect(window, 0, false);
    }

    private bool Copy()
    {
        nint memory = GlobalAlloc(0x42, (nuint)(fact.Length + 1) * 2);
        if (memory == 0) return false;
        try
        {
            nint buffer = GlobalLock(memory);
            if (buffer == 0) return false;
            try { fact.AsSpan().CopyTo(new Span<char>((void*)buffer, fact.Length)); }
            finally { GlobalUnlock(memory); }
            if (!OpenClipboard(window)) return false;
            try
            {
                if (!EmptyClipboard() || SetClipboardData(13, memory) == 0) return false;
                memory = 0;
                return true;
            }
            finally { CloseClipboard(); }
        }
        finally { if (memory != 0) GlobalFree(memory); }
    }
}
