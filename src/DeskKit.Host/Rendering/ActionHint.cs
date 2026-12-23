using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

// Icon-only controls retain their existing accessible names. Allocate a popup only during hover.
public static unsafe class ActionHint
{
    private const nuint HintId = 0xDA71;

    public static void Attach(nint button)
    {
        if (button != 0) SetWindowSubclass(button, &ButtonProc, HintId, 0);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint ButtonProc(nint hwnd, uint msg, nuint wp, nint lp, nuint id, nuint state)
    {
        // 0 = outside, 1 = awaiting hover, otherwise the visible popup handle.
        if (msg == 0x200 && state == 0 && (wp & 0x13) == 0)
        {
            var track = new Track { Size = (uint)sizeof(Track), Flags = 3, Window = hwnd, Time = 500 };
            if (TrackMouseEvent(ref track)) SetWindowSubclass(hwnd, &ButtonProc, id, 1);
        }
        else if (msg == 0x2A1 && state == 1 && (wp & 0x13) == 0)
        {
            nint tip = Show(hwnd);
            if (tip != 0 && !SetWindowSubclass(hwnd, &ButtonProc, id, (nuint)tip)) DestroyWindow(tip);
        }
        else if (state != 0 && (msg is 0x2A3 or 0x201 or 0x204 or 0x207 or 0x100 or 0x1F or 0x82
            or 0x18 or 0xA or 0xC or 0x2E3 or 0x1A || msg == 0x47 && !IsWindowVisible(hwnd)))
        {
            SetWindowSubclass(hwnd, &ButtonProc, id, 0);
            if (state != 1) DestroyWindow((nint)state);
        }
        if (msg == 0x82) RemoveWindowSubclass(hwnd, &ButtonProc, id);
        return DefSubclassProc(hwnd, msg, wp, lp);
    }

    private static nint Show(nint button)
    {
        char* name = stackalloc char[128];
        int count = GetWindowTextW(button, name, 128);
        var screen = new Monitor { Size = (uint)sizeof(Monitor) };
        if (count == 0 || !IsWindowVisible(button) || !GetWindowRect(button, out Rect anchor) ||
            !GetMonitorInfoW(MonitorFromWindow(button, 2), ref screen)) return 0;
        int dpi = (int)GetDpiForWindow(button);
        int D(int value) => (value * dpi + 48) / 96;
        nint font = CreateFontW(-D(13), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
        if (font == 0) return 0;
        nint dc = GetDC(button);
        if (dc == 0) { DeleteObject(font); return 0; }
        nint old = SelectObject(dc, font);
        Rect text = default;
        DrawTextW(dc, name, count, ref text, 0xC20);
        SelectObject(dc, old);
        ReleaseDC(button, dc);

        int width = text.Right + D(20), height = Math.Max(D(28), text.Bottom + D(10));
        Rect area = screen.Work;
        int x = Math.Clamp((anchor.Left + anchor.Right - width) / 2, area.Left, Math.Max(area.Left, area.Right - width));
        int y = anchor.Bottom + D(6);
        if (y + height > area.Bottom) y = Math.Max(area.Top, anchor.Top - height - D(6));
        // NOACTIVATE | TOOLWINDOW | TRANSPARENT | TOPMOST. No input or taskbar presence.
        nint tip = CreateWindowExW(0x080000A8, "Static", name, 0x80000000, x, y, width, height,
            GetAncestor(button, 2), 0, 0, 0);
        if (tip == 0 || !SetWindowSubclass(tip, &HintProc, HintId, (nuint)font))
        {
            if (tip != 0) DestroyWindow(tip);
            DeleteObject(font);
            return 0;
        }
        int diameter = D(12);
        nint region = CreateRoundRectRgn(0, 0, width + 1, height + 1, diameter, diameter);
        if (region != 0 && SetWindowRgn(tip, region, false) == 0) DeleteObject(region);
        ShowWindow(tip, 4);
        return tip;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint HintProc(nint hwnd, uint msg, nuint wp, nint lp, nuint id, nuint font)
    {
        if (msg == 0x84) return -1;
        if (msg == 0x14) return 1;
        if (msg == 0xF)
        {
            Paint paint;
            nint dc = BeginPaint(hwnd, out paint);
            if (dc != 0)
            {
                var contrast = new Contrast { Size = (uint)sizeof(Contrast) };
                bool system = !SystemParametersInfoW(0x42, contrast.Size, ref contrast, 0) || (contrast.Flags & 1) != 0;
                GetClientRect(hwnd, out Rect bounds);
                SetDCBrushColor(dc, system ? GetSysColor(24) : 0x37291F);
                FillRect(dc, in bounds, GetStockObject(18));
                nint old = SelectObject(dc, (nint)font);
                SetBkMode(dc, 1);
                SetTextColor(dc, system ? GetSysColor(23) : 0xFFFFFF);
                char* name = stackalloc char[128];
                int count = GetWindowTextW(hwnd, name, 128);
                DrawTextW(dc, name, count, ref bounds, 0x825);
                SelectObject(dc, old);
            }
            EndPaint(hwnd, in paint);
            return 0;
        }
        if (msg == 0x82)
        {
            RemoveWindowSubclass(hwnd, &HintProc, id);
            DeleteObject((nint)font);
        }
        return DefSubclassProc(hwnd, msg, wp, lp);
    }

    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct Monitor { public uint Size; public Rect Screen, Work; public uint Flags; }
    [StructLayout(LayoutKind.Sequential)] private struct Track { public uint Size, Flags; public nint Window; public uint Time; }
    [StructLayout(LayoutKind.Sequential)] private struct Contrast { public uint Size, Flags; public nint Scheme; }
    [StructLayout(LayoutKind.Sequential)] private struct Paint { public nint Dc; public int Erase; public Rect Area; public int Restore, Update; public fixed byte Reserved[32]; }

    [DllImport("user32")] private static extern bool TrackMouseEvent(ref Track track);
    [DllImport("user32")] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32")] private static extern nint MonitorFromWindow(nint hwnd, int flags);
    [DllImport("user32")] private static extern bool GetMonitorInfoW(nint monitor, ref Monitor info);
    [DllImport("user32")] private static extern nint GetAncestor(nint hwnd, uint flags);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint CreateWindowExW(uint ex, string type, char* name, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint param);
    [DllImport("user32")] private static extern bool ShowWindow(nint hwnd, int show);
    [DllImport("user32")] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32")] private static extern int SetWindowRgn(nint hwnd, nint region, bool redraw);
    [DllImport("user32")] private static extern bool GetClientRect(nint hwnd, out Rect rect);
    [DllImport("user32")] private static extern bool GetWindowRect(nint hwnd, out Rect rect);
    [DllImport("user32")] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32")] private static extern int GetWindowTextW(nint hwnd, char* text, int max);
    [DllImport("user32")] private static extern nint GetDC(nint hwnd);
    [DllImport("user32")] private static extern int ReleaseDC(nint hwnd, nint dc);
    [DllImport("user32")] private static extern nint BeginPaint(nint hwnd, out Paint paint);
    [DllImport("user32")] private static extern bool EndPaint(nint hwnd, in Paint paint);
    [DllImport("user32")] private static extern bool SystemParametersInfoW(uint action, uint size, ref Contrast contrast, uint flags);
    [DllImport("user32")] private static extern uint GetSysColor(int index);
    [DllImport("user32")] private static extern int FillRect(nint dc, in Rect rect, nint brush);
    [DllImport("user32")] private static extern int DrawTextW(nint dc, char* text, int count, ref Rect bounds, uint format);
    [DllImport("gdi32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint CreateFontW(int height, int width, int angle, int orientation, int weight, uint italic, uint underline, uint strike, uint charset, uint output, uint clip, uint quality, uint pitch, string family);
    [DllImport("gdi32")] private static extern nint CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);
    [DllImport("gdi32")] private static extern nint GetStockObject(int index);
    [DllImport("gdi32")] private static extern nint SelectObject(nint dc, nint handle);
    [DllImport("gdi32")] private static extern bool DeleteObject(nint handle);
    [DllImport("gdi32")] private static extern uint SetTextColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern uint SetDCBrushColor(nint dc, uint color);
    [DllImport("gdi32")] private static extern int SetBkMode(nint dc, int mode);
    [DllImport("comctl32")] private static extern bool SetWindowSubclass(nint hwnd, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> proc, nuint id, nuint data);
    [DllImport("comctl32")] private static extern bool RemoveWindowSubclass(nint hwnd, delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> proc, nuint id);
    [DllImport("comctl32")] private static extern nint DefSubclassProc(nint hwnd, uint msg, nuint wp, nint lp);
}
