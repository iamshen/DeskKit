using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;
using ScreenPoint = System.Drawing.Point;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    private readonly FenceTabDrag tabDrag = new();
    private IReadOnlyList<FenceTab> tabs = [];
    private int activeTab;
    private int firstTab;
    private Action<string>? selectTab;
    private Action<string, ScreenPoint>? detachTab;

    public void ConfigureTabs(FencePlacement model, Action<string> select, Action<string, ScreenPoint> detach)
    {
        tabs = model.Tabs;
        activeTab = 0;
        string? id = model.ActiveTab?.Id;
        for (int index = 0; index < tabs.Count; index++)
        {
            if (tabs[index].Id == id)
            {
                activeTab = index;
                break;
            }
        }
        selectTab = select;
        detachTab = detach;
        firstTab = 0;
        if (TabStrip() is FenceTabStrip strip)
        {
            firstTab = Math.Max(0, activeTab + 1 - strip.Visible);
            SetWindowTextW(Hwnd, TabCaption(title));
            Redraw();
        }
    }

    public bool ContainsTitle(ScreenPoint screen)
    {
        if (iconsOnly || Hwnd == 0 || dpi == 0 || !TabsIsWindowVisible(Hwnd))
            return false;
        Point client = new() { X = screen.X, Y = screen.Y };
        return ScreenToClient(Hwnd, ref client) && client.X >= 0 && client.Y >= 0 &&
            client.X < width && client.Y * 96f / dpi < FenceTokens.Header;
    }

    public void FocusTabs() => TabsSetFocus(Hwnd);

    private string TabCaption(string caption) => tabs.Count > 1 ? $"{caption} · {TabName(tabs[activeTab])}" : caption;

    private FenceTabStrip? TabStrip() => !collapsed && tabs.Count > 1 && dpi > 0
        ? new FenceTabStrip(tabs, activeTab, firstTab, width * 96f / dpi)
        : null;

    private bool HandleTabMessage(uint message, nuint key, nint parameter)
    {
        if (TabStrip() is not FenceTabStrip strip)
            return false;

        if (message == 0x100 && key == 9 && GetKeyState(0x11) < 0) // Ctrl+Tab
        {
            int direction = GetKeyState(0x10) < 0 ? -1 : 1;
            selectTab?.Invoke(tabs[(activeTab + direction + tabs.Count) % tabs.Count].Id);
            return true;
        }

        Point point = new() { X = (short)(long)parameter, Y = (short)((long)parameter >> 16) };
        if (message == 0x20A) // WM_MOUSEWHEEL delivers screen coordinates.
        {
            if (!ScreenToClient(Hwnd, ref point) ||
                point.Y * 96f / dpi < FenceTabStrip.Top || point.Y * 96f / dpi >= FenceTabStrip.Bottom)
                return false;
            int delta = (short)(key >> 16);
            firstTab = Math.Clamp(strip.First - Math.Sign(delta), 0, tabs.Count - strip.Visible);
            Redraw();
            return true;
        }

        int index = strip.Hit(point.X * 96f / dpi, point.Y * 96f / dpi);
        return tabDrag.Handle(Hwnd, message, key, parameter, index >= 0 ? tabs[index].Id : null,
            !IsLocked, selectTab!, detachTab!);
    }

    internal static string TabName(FenceTab tab) => string.IsNullOrWhiteSpace(tab.Name) ? tab.Id : tab.Name;

    [DllImport("user32", EntryPoint = "IsWindowVisible", ExactSpelling = true)]
    private static extern bool TabsIsWindowVisible(nint hwnd);

    [DllImport("user32", ExactSpelling = true)]
    private static extern short GetKeyState(int key);

    [DllImport("user32", EntryPoint = "SetFocus", ExactSpelling = true)]
    private static extern nint TabsSetFocus(nint hwnd);
}
