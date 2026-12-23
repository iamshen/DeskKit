using System.ComponentModel;
using System.Runtime.InteropServices;

namespace DeskKit.App;

// Build a short-lived popup. GetSystemMenu belongs to the window and outlives MenuSurface.
internal sealed unsafe class WidgetMenu(nint owner) : IDisposable
{
    private readonly nint system = GetSystemMenu(owner, false);
    internal nint Handle { get; } = CreateMenu();

    private static nint CreateMenu()
    {
        nint menu = CreatePopupMenu();
        return menu != 0 ? menu : throw new Win32Exception();
    }

    internal void Divider() => Append(Handle, 0x800, 0, "");

    internal void Command(uint id, string? label = null)
    {
        uint state = GetMenuState(system, id, 0);
        if (state == uint.MaxValue) throw new InvalidOperationException("未注册的组件菜单命令");
        if (label == null)
        {
            char* text = stackalloc char[128];
            int length = GetMenuStringW(system, id, text, 128, 0);
            if (length <= 0) throw new Win32Exception();
            label = new string(text, 0, length);
        }
        Append(Handle, state & 0xB, id, label); // disabled, grayed and checked
    }

    internal void WindowActions(string component)
    {
        bool Has(uint id) => GetMenuState(system, id, 0) != uint.MaxValue;
        // The calendar has only Move and Close. Don't add a single-item submenu.
        if (!Has(0xF000) && !Has(0xF120) && !Has(0xF020) && !Has(0xF030))
        {
            if (Has(0xF010)) Command(0xF010, "移动窗口");
        }
        else
        {
            nint child = CreateMenu();
            try
            {
                Add(0xF120, "还原");
                Add(0xF010, "移动");
                Add(0xF000, "调整大小");
                Add(0xF020, "最小化");
                Add(0xF030, "最大化");
                Append(Handle, 0x10, (nuint)child, "窗口操作");
            }
            catch { DestroyMenu(child); throw; }

            void Add(uint id, string label)
            {
                uint state = GetMenuState(system, id, 0);
                if (state != uint.MaxValue) Append(child, state & 3, id, label);
            }
        }
        Command(0xF060, $"关闭{component}\tAlt+F4");
    }

    private static void Append(nint menu, uint flags, nuint command, string text)
    {
        if (!AppendMenuW(menu, flags, command, text)) throw new Win32Exception();
    }

    internal void Show(int x, int y, Func<uint, uint?>? swatch = null)
    {
        uint command;
        using (new NativeControls.MenuSurface(owner, Handle, x, y, swatch))
            command = TrackPopupMenuEx(Handle, 0x102, x, y, owner, 0);
        if (command != 0) SendMessageW(owner, 0x112, command, 0);
    }

    public void Dispose() => DestroyMenu(Handle);

    [DllImport("user32")] private static extern nint GetSystemMenu(nint hwnd, bool revert);
    [DllImport("user32", SetLastError = true)] private static extern nint CreatePopupMenu();
    [DllImport("user32")] private static extern bool DestroyMenu(nint menu);
    [DllImport("user32")] private static extern uint GetMenuState(nint menu, uint id, uint flags);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetMenuStringW(nint menu, uint id, char* text, int count, uint flags);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool AppendMenuW(nint menu, uint flags, nuint command, string text);
    [DllImport("user32")] private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint owner, nint parameters);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint msg, nuint wp, nint lp);
}
