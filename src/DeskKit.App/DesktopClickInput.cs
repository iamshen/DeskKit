using System.ComponentModel;
using System.Drawing;
using System.Runtime.InteropServices;
using DeskKit.Core.Engine;
using DeskKit.Host.Desktop;

namespace DeskKit.App;

internal sealed unsafe class DesktopClickInput : IDisposable
{
    private readonly DesktopClickPair clicks = new();
    private readonly Action clearSelection;
    private readonly Action? toggle;

    public DesktopClickInput(nint target, Action clearSelection, Action? toggle)
    {
        this.clearSelection = clearSelection;
        this.toggle = toggle;
        var request = new RawDevice { Page = 1, Usage = 2, Flags = 0x100, Window = target };
        if (!RegisterRawInputDevices(ref request, 1, (uint)sizeof(RawDevice)))
            throw new Win32Exception();
    }

    public void Input(nint raw)
    {
        RawMousePacket packet = default;
        uint length = (uint)sizeof(RawMousePacket);
        if (GetRawInputData(raw, 0x10000003, &packet, ref length, (uint)sizeof(RawHeader)) != length ||
            packet.Header.Type != 0 || (packet.Buttons & 5) == 0) // Left or right button down
            return;
        uint packed = GetMessagePos();
        var position = new Point(unchecked((short)packed), unchecked((short)(packed >> 16)));
        bool blank = DesktopManager.IsBlankDesktopPoint(position);
        if (blank)
        {
            clearSelection();
            DesktopManager.ClearHiddenIconSelection();
        }
        if (toggle is not null && clicks.Press(blank && (packet.Buttons & 1) != 0, position.X, position.Y,
                unchecked((uint)GetMessageTime()), GetDoubleClickTime(), GetSystemMetrics(36), GetSystemMetrics(37)))
            toggle();
    }

    public void Dispose()
    {
        var remove = new RawDevice { Page = 1, Usage = 2, Flags = 1 };
        RegisterRawInputDevices(ref remove, 1, (uint)sizeof(RawDevice));
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawDevice { public ushort Page, Usage; public uint Flags; public nint Window; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawHeader { public uint Type, Size; public nint Device, WParam; }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawMousePacket
    {
        public RawHeader Header;
        public ushort Flags, Padding;
        public uint Buttons, RawButtons;
        public int X, Y;
        public uint Extra;
    }

    [DllImport("user32", SetLastError = true)] private static extern bool RegisterRawInputDevices(ref RawDevice device, uint count, uint size);
    [DllImport("user32")] private static extern uint GetRawInputData(nint raw, uint command, RawMousePacket* data, ref uint length, uint headerSize);
    [DllImport("user32")] private static extern uint GetDoubleClickTime();
    [DllImport("user32")] private static extern int GetSystemMetrics(int metric);
    [DllImport("user32")] private static extern int GetMessageTime();
    [DllImport("user32")] private static extern uint GetMessagePos();
}
