using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using DeskKit.Core.Layouts;
using DeskKit.Core.Settings;
using DeskKit.Host.Desktop;
using DeskKit.Host.Rendering;

namespace DeskKit.App;

internal sealed class WidgetPanelWindow(nint window, string directory, string section, string component, bool desktopHosted)
    : IDisposable
{
    private const uint TopmostCommand = 0x1140, MonitorCommand = 0x1150;
    private const int StyleIndex = -16;
    private const uint Child = 0x40000000, Popup = 0x80000000;
    private bool embedded, selectingMonitor;
    private Placement placement;
    private Rectangle? resizeAnchor;
    public bool HasSavedCoordinates => placement.X.HasValue && placement.Y.HasValue;

    public void Initialize()
    {
        var state = (SettingsDocument.Read(directory)["widgets"] as JsonObject)?[section] as JsonObject;
        placement = new(ReadValue<bool>("topmost") ?? false,
            state?["display"] is JsonValue display && display.TryGetValue<string>(out var identity) ? identity : null,
            ReadValue<int>("x"), ReadValue<int>("y"));

        nint menu = GetSystemMenu(window, false);
        if (!AppendMenuW(menu, 0, TopmostCommand, $"{component}置顶") ||
            !AppendMenuW(menu, 0, MonitorCommand, "固定到显示器…"))
            throw new Win32Exception();
        ApplyLayer(placement.Topmost);
        RefreshPosition();
        UpdateMenu();

        T? ReadValue<T>(string property) where T : struct =>
            state?[property] is JsonValue value && value.TryGetValue<T>(out T result) ? result : null;
    }

    public void AfterShow()
    {
        if (placement.Topmost)
            Try(() => PositionAtZOrder(-1));
    }

    private void UpdateMenu()
    {
        nint menu = GetSystemMenu(window, false);
        CheckMenuItem(menu, TopmostCommand, placement.Topmost ? 8u : 0);
        CheckMenuItem(menu, MonitorCommand, WidgetMonitor.IsPin(placement.Display) ? 8u : 0);
    }

    public bool Handle(uint message, nuint key, nint parameter)
    {
        if (message == 0x112 && (key & 0xfff0) is TopmostCommand or MonitorCommand)
        {
            Try(() =>
            {
                if ((key & 0xfff0) == TopmostCommand)
                    ChangeLayer();
                else
                    SelectMonitor();
            });
            return true;
        }
        if (embedded && (message == 0x00A5 && key == 2 || message == 0x104 && key == 32))
        {
            Try(() => ShowSystemMenu(message == 0x104 ? -1 : parameter));
            return true;
        }
        if (message == 0x232) // WM_EXITSIZEMOVE
            Try(SavePosition);
        else if (!desktopHosted && message == 0x007E)
            Try(RefreshPosition);
        return false;
    }

    public void DisplayChanged()
    {
        if (WidgetMonitor.IsPin(placement.Display))
            Try(RefreshPosition);
    }

    private void Try(Action action)
    {
        try { action(); }
        catch (Exception error) when (error is InvalidDataException || TodoPanel.IsOperationError(error))
        {
            MessageBoxW(window, error.Message, $"{component}操作失败", 0x10);
        }
    }

    private void ChangeLayer()
    {
        Placement next = placement with { Topmost = !placement.Topmost };
        try
        {
            ApplyLayer(next.Topmost);
            Write(next);
        }
        catch
        {
            ApplyLayer(placement.Topmost);
            throw;
        }
        UpdateMenu();
    }

    private void ApplyLayer(bool topmost)
    {
        var bounds = GetBounds();
        uint style = unchecked((uint)GetWindowLongPtrW(window, StyleIndex));
        if (desktopHosted && !topmost)
        {
            if (!embedded)
            {
                PositionAtZOrder(-2);
                SetStyle((style & ~Popup) | Child);
                DesktopManager.AttachDesktopWindow(window);
                embedded = true;
            }
            return;
        }

        if ((style & Child) != 0)
        {
            if (SetParent(window, 0) == 0 && Marshal.GetLastPInvokeError() != 0)
                throw new Win32Exception();
            if (embedded)
                DesktopManager.DetachDesktopWindow(window);
            embedded = false;
            SetStyle((style & ~Child) | Popup);
        }
        if (!SetWindowPos(window, topmost ? -1 : -2, bounds.X, bounds.Y, 0, 0, 0x31))
            throw new Win32Exception();
    }

    private void PositionAtZOrder(nint order)
    {
        if (!SetWindowPos(window, order, 0, 0, 0, 0, 0x13))
            throw new Win32Exception();
    }

    private void SetStyle(uint style)
    {
        if (SetWindowLongPtrW(window, StyleIndex, (nint)style) == 0 && Marshal.GetLastPInvokeError() != 0)
            throw new Win32Exception();
    }

    private void SelectMonitor()
    {
        using var modal = new WidgetLiveSync.ModalEdit();
        if (selectingMonitor)
            return;
        selectingMonitor = true;
        try { ChooseMonitor(); }
        finally { selectingMonitor = false; }
    }

    private void ChooseMonitor()
    {
        WidgetMonitor[] displays = WidgetMonitor.Read();
        if (displays.Length == 0)
            throw new InvalidOperationException("找不到可用的显示器。");
        int? result = WidgetMonitorPicker.Select(window, $"固定{component}显示器", displays, placement.Display);
        if (result is null || result > displays.Length || !IsWindow(window))
            return;
        string? chosen = result > 0 ? displays[result.Value - 1].Pin : null;

        displays = WidgetMonitor.Read();
        if (displays.Length == 0)
            return;
        Rectangle bounds = GetBounds();
        var current = FenceMonitors.FindForBounds(displays.Select(display => display.Monitor).ToArray(), bounds);
        var target = chosen is null ? current : WidgetMonitor.Find(displays, chosen).Monitor;
        if (target.Display is null)
            throw new InvalidOperationException("所选显示器已断开，请重新选择。");

        string key = chosen ?? current.Display.DeviceId;
        if (string.Equals(placement.Display, key, StringComparison.OrdinalIgnoreCase))
            return;
        var logical = current.ToLogical(bounds);
        var resolved = WidgetMonitor.Place(target, logical);
        Move(resolved);
        try { SaveCoordinates(target, key, resolved); }
        catch
        {
            Move(bounds);
            throw;
        }
        UpdateMenu();
    }

    private void RefreshPosition()
    {
        if (placement.X is not int x || placement.Y is not int y)
            return;
        var monitors = FenceMonitors.Read();
        if (monitors.Length == 0)
            return;
        Rectangle bounds = GetBounds();
        var size = FenceMonitors.FindForBounds(monitors, bounds).ToLogical(bounds);
        var target = WidgetMonitor.Resolve(monitors, placement.Display);
        Move(WidgetMonitor.Place(target, new LayoutRect(x, y, size.Width, size.Height)));
    }

    private void SavePosition()
    {
        resizeAnchor = null;
        var monitors = WidgetMonitor.Read();
        if (monitors.Length == 0)
            return;
        Rectangle bounds = GetBounds();
        bool pinned = WidgetMonitor.IsPin(placement.Display);
        var target = pinned ? WidgetMonitor.Find(monitors, placement.Display!).Monitor :
            FenceMonitors.FindForBounds(monitors.Select(monitor => monitor.Monitor).ToArray(), bounds);
        if (target.Display is null)
            return;
        if (pinned)
        {
            bounds = WidgetMonitor.Place(target, target.ToLogical(bounds));
            Move(bounds);
        }
        SaveCoordinates(target, pinned ? placement.Display! : target.Display.DeviceId, bounds);
    }

    private void SaveCoordinates(FenceMonitor monitor, string display, Rectangle bounds)
    {
        var position = monitor.ToLogical(bounds);
        Write(placement with { Display = display, X = (int)Math.Round(position.X), Y = (int)Math.Round(position.Y) });
    }

    private void Write(Placement next)
    {
        SettingsDocument.Update(directory, document =>
        {
            document["widgets"] ??= new JsonObject();
            if (document["widgets"] is not JsonObject widgets)
                throw new InvalidDataException("轻办公设置必须为对象。");
            widgets[section] ??= new JsonObject();
            if (widgets[section] is not JsonObject state)
                throw new InvalidDataException($"{component}窗口设置必须为对象。");
            state["topmost"] = next.Topmost;
            state["display"] = next.Display;
            state["x"] = next.X;
            state["y"] = next.Y;
        });
        placement = next;
    }

    private Rectangle GetBounds()
    {
        if (!GetWindowRect(window, out Rect bounds))
            throw new Win32Exception();
        return Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
    }

    public bool TryResize(int height, IEnumerable<nint> occupied, bool avoidOverlap)
    {
        Rectangle current = GetBounds();
        var monitors = FenceMonitors.Read();
        if (monitors.Length == 0) return false;
        Rectangle work = FenceMonitors.FindForBounds(monitors, current).WorkBounds;
        if (height > work.Height || current.Width > work.Width) return false;
        int x = Math.Clamp(current.Left, work.Left, work.Right - current.Width);
        int y = Math.Clamp(current.Top, work.Top, work.Bottom - height);
        Rectangle desired = new(x, y, current.Width, height);
        var obstacles = new List<Rectangle>();
        foreach (nint peer in occupied)
        {
            if (peer != 0 && peer != window && IsWindowVisible(peer) && GetWindowRect(peer, out Rect bounds))
            {
                Rectangle obstacle = Rectangle.FromLTRB(bounds.Left, bounds.Top, bounds.Right, bounds.Bottom);
                if (obstacle.IntersectsWith(work)) obstacles.Add(obstacle);
            }
        }
        // Expanding may temporarily shift a manually positioned calendar.
        // Restore its anchor when it fits again, without persisting automatic moves.
        if (resizeAnchor is Rectangle anchor && height <= anchor.Height)
        {
            Rectangle restored = new(anchor.Location, new Size(current.Width, height));
            if (work.Contains(restored) && !obstacles.Any(restored.IntersectsWith))
            {
                Move(restored);
                resizeAnchor = null;
                return true;
            }
        }
        if (!avoidOverlap)
        {
            Move(desired);
            return true;
        }
        if (!obstacles.Any(desired.IntersectsWith))
        {
            if (height > current.Height && desired.Location != current.Location)
                resizeAnchor ??= current;
            Move(desired);
            return true;
        }
        var xs = obstacles.SelectMany(b => new[] { b.Left - current.Width, b.Right }).Append(x).Append(work.Left).Append(work.Right - current.Width);
        var ys = obstacles.SelectMany(b => new[] { b.Top - height, b.Bottom }).Append(y).Append(work.Top).Append(work.Bottom - height);
        var candidate = (from left in xs.Distinct()
                         from top in ys.Distinct()
                         let bounds = new Rectangle(left, top, current.Width, height)
                         where work.Contains(bounds) && !obstacles.Any(bounds.IntersectsWith)
                         orderby Math.Abs((long)left - current.X) + Math.Abs((long)top - current.Y)
                         select (Rectangle?)bounds).FirstOrDefault();
        if (candidate is not Rectangle position) return false;
        if (height > current.Height && position.Location != current.Location)
            resizeAnchor ??= current;
        Move(position);
        return true;
    }

    [DllImport("user32")]
    private static extern bool IsWindowVisible(nint window);

    private void Move(Rectangle bounds)
    {
        if (bounds == GetBounds())
            return;
        var point = new PointNative { X = bounds.X, Y = bounds.Y };
        if (embedded && !ScreenToClient(GetParent(window), ref point) ||
            !SetWindowPos(window, 0, point.X, point.Y, bounds.Width, bounds.Height, 0x14))
            throw new Win32Exception();
    }

    private void ShowSystemMenu(nint parameter)
    {
        var bounds = GetBounds();
        int x = parameter == -1 ? bounds.Left + 8 : unchecked((short)parameter);
        int y = parameter == -1 ? bounds.Top + 24 : unchecked((short)(parameter >> 16));
        uint chosen = TrackPopupMenuEx(GetSystemMenu(window, false), 0x0102, x, y, window, 0);
        if (chosen != 0)
            SendMessageW(window, 0x112, chosen, 0);
    }

    public void ShowMenu(nint button)
    {
        if (!GetWindowRect(button, out Rect bounds)) throw new Win32Exception();
        uint chosen = TrackPopupMenuEx(GetSystemMenu(window, false), 0x0102, bounds.Left, bounds.Bottom, window, 0);
        if (chosen != 0) SendMessageW(window, 0x112, chosen, 0);
    }

    public void Dispose()
    {
        if (embedded)
            DesktopManager.DetachDesktopWindow(window);
        embedded = false;
    }

    private readonly record struct Placement(bool Topmost, string? Display, int? X, int? Y);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] private struct PointNative { public int X, Y; }

    [DllImport("user32")] private static extern nint GetSystemMenu(nint hwnd, bool revert);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern bool AppendMenuW(nint menu, uint flags, nuint command, string text);
    [DllImport("user32")] private static extern uint CheckMenuItem(nint menu, uint command, uint flags);
    [DllImport("user32")] private static extern uint TrackPopupMenuEx(nint menu, uint flags, int x, int y, nint hwnd, nint parameters);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint msg, nuint wp, nint lp);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetWindowLongPtrW(nint hwnd, int index);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern nint SetWindowLongPtrW(nint hwnd, int index, nint value);
    [DllImport("user32", SetLastError = true)] private static extern bool SetWindowPos(nint hwnd, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32", SetLastError = true)] private static extern nint SetParent(nint hwnd, nint parent);
    [DllImport("user32")] private static extern nint GetParent(nint hwnd);
    [DllImport("user32", SetLastError = true)] private static extern bool ScreenToClient(nint hwnd, ref PointNative point);
    [DllImport("user32", SetLastError = true)] private static extern bool GetWindowRect(nint hwnd, out Rect bounds);
    [DllImport("user32")] private static extern bool IsWindow(nint hwnd);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern int MessageBoxW(nint hwnd, string message, string title, uint type);
}
