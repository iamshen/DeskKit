using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.App;

internal static unsafe partial class NativeControls
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MenuItem
    {
        public uint Size, Mask, Type, State, Id;
        public nint Submenu, Checked, Unchecked;
        public nuint Data;
        public char* Text;
        public uint Length;
        public nint Bitmap;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MenuMeasure
    {
        public uint Type, Id, Item, Width, Height;
        public nuint Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MenuInfo
    {
        public uint Size, Mask, Style, Height;
        public nint Background;
        public uint Help;
        public nuint Data;
    }

    // One temporary scope per TrackPopupMenu. Never apply to Explorer or system menus.
    internal sealed class MenuSurface : IDisposable
    {
        private readonly record struct Entry(string Label, string Shortcut, int Width, bool Submenu, uint? Swatch);
        private readonly List<Entry> entries = [];
        private readonly nint owner, font;
        private readonly int dpi;
        private GCHandle self;

        internal MenuSurface(nint owner, nint menu, int x, int y, Func<uint, uint?>? swatch = null)
        {
            this.owner = owner;
            if (SystemDrawing()) return;
            nint monitor = MonitorFromPoint(new MenuPoint(x, y), 2);
            dpi = monitor != 0 && GetDpiForMonitor(monitor, 0, out uint scale, out _) == 0
                ? (int)scale : (int)GetDpiForWindow(owner);
            font = CheckMarkFont(-D(13), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 5, 0, "Segoe UI");
            if (font == 0) return;
            nint dc = GetWindowDC(owner);
            if (dc == 0) return;
            nint old = SelectObject(dc, font);
            try
            {
                self = GCHandle.Alloc(this);
                nuint token = (nuint)GCHandle.ToIntPtr(self);
                if (SetWindowSubclass(owner, &MenuProc, token, token)) Prepare(menu, dc, swatch);
            }
            finally
            {
                SelectObject(dc, old);
                ReleaseDC(owner, dc);
            }
        }

        private int D(int dip) => Dip(dip, dpi);

        private void Prepare(nint menu, nint dc, Func<uint, uint?>? swatch)
        {
            var info = new MenuInfo { Size = (uint)sizeof(MenuInfo), Mask = 2, Background = GetStockObject(0) };
            SetMenuInfo(menu, in info);
            int count = GetMenuItemCount(menu);
            char* buffer = stackalloc char[256];
            for (uint i = 0; i < count; i++)
            {
                var item = new MenuItem { Size = (uint)sizeof(MenuItem), Mask = 0x146, Text = buffer, Length = 256 };
                if (!GetMenuItemInfoW(menu, i, true, ref item)) continue;
                if (item.Submenu != 0) Prepare(item.Submenu, dc, swatch);
                bool divider = (item.Type & 0x800) != 0;
                if ((item.Type & 0x104) != 0 || !divider && (item.Length == 0 || item.Length >= 255)) continue;
                // Keep MIIM_STRING intact for accessibility and native keyboard navigation.
                string text = divider ? "" : new(buffer, 0, (int)item.Length);
                int tab = text.IndexOf('\t');
                string label = tab < 0 ? text : text[..tab];
                string shortcut = tab < 0 ? "" : text[(tab + 1)..];
                int width = Measure(dc, label) + D(44);
                if (shortcut.Length > 0) width += D(32) + Measure(dc, shortcut);
                uint? color = divider || item.Submenu != 0 ? null : swatch?.Invoke(item.Id);
                if (color.HasValue) width += D(28);
                entries.Add(new(label, shortcut, Math.Max(width, D(144)), item.Submenu != 0, color));
                item.Mask = 0x120; // MIIM_FTYPE | MIIM_DATA
                item.Type |= 0x100;
                item.Data = (nuint)entries.Count;
                SetMenuItemInfoW(menu, i, true, ref item);
            }
        }

        private static int Measure(nint dc, string label)
        {
            Rect rect = default;
            fixed (char* text = label) DrawTextW(dc, text, label.Length, ref rect, 0xC20);
            return rect.Right;
        }

        [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
        private static nint MenuProc(nint hwnd, uint msg, nuint wp, nint lp, nuint id, nuint data)
        {
            if (msg == 0x121 && wp == 2 && lp != 0) // WM_ENTERIDLE, MSGF_MENU
            {
                uint corner = 3, border = Line;
                DwmSetWindowAttribute(lp, 33, in corner, sizeof(uint));
                DwmSetWindowAttribute(lp, 34, in border, sizeof(uint));
            }
            if (msg is 0x2B or 0x2C && lp != 0 && *(uint*)lp == 1) // ODT_MENU
            {
                var surface = (MenuSurface)GCHandle.FromIntPtr((nint)data).Target!;
                nuint index = msg == 0x2B ? ((Row*)lp)->Data : ((MenuMeasure*)lp)->Data;
                if (index > 0 && index <= (nuint)surface.entries.Count)
                {
                    Entry entry = surface.entries[(int)index - 1];
                    if (msg == 0x2B) surface.Draw(in *(Row*)lp, entry);
                    else
                    {
                        ((MenuMeasure*)lp)->Width = (uint)entry.Width;
                        ((MenuMeasure*)lp)->Height = (uint)surface.D(entry.Label.Length == 0 ? 9 : 30);
                    }
                    return 1;
                }
            }
            return DefSubclassProc(hwnd, msg, wp, lp);
        }

        private void Draw(in Row row, Entry entry)
        {
            nint dc = row.Dc;
            int saved = SaveDC(dc);
            if (saved == 0) return;
            bool disabled = (row.State & 6) != 0;
            bool active = (row.State & 1) != 0 && !disabled;
            Rect rect = row.Bounds;
            FillRect(dc, in rect, GetStockObject(0));
            if (entry.Label.Length == 0)
            {
                rect.Left += D(12);
                rect.Right -= D(12);
                rect.Top = (rect.Top + rect.Bottom) / 2;
                rect.Bottom = rect.Top + 1;
                SetDCBrushColor(dc, Pressed);
                FillRect(dc, in rect, GetStockObject(18));
                RestoreDC(dc, saved);
                return;
            }
            if (active)
            {
                rect.Left += D(3);
                rect.Right -= D(3);
                rect.Top += D(1);
                rect.Bottom -= D(1);
                // Windows draws the selected submenu arrow in white after WM_DRAWITEM.
                uint fill = entry.Submenu ? Ink : Pressed;
                Box(dc, rect, D(6), fill, fill);
            }
            rect = row.Bounds;
            if ((row.State & 8) != 0)
            {
                Rect mark = rect;
                mark.Left += D(5);
                mark.Right = mark.Left + D(20);
                PaintCheckMark(dc, mark, dpi, disabled ? Muted : Accent);
            }
            SelectObject(dc, font);
            SetBkMode(dc, 1);
            SetTextColor(dc, disabled ? Muted : active && entry.Submenu ? White : Ink);
            rect.Left += D(28);
            rect.Right -= D(14);
            if (entry.Swatch is uint rgb)
            {
                int top = (rect.Top + rect.Bottom - D(14)) / 2;
                Rect chip = new() { Left = rect.Right - D(20), Right = rect.Right, Top = top, Bottom = top + D(14) };
                uint color = (rgb & 0xFF00) | ((rgb & 0xFF) << 16) | (rgb >> 16);
                Box(dc, chip, D(4), color, StrongLine);
                rect.Right = chip.Left - D(8);
            }
            fixed (char* label = entry.Label) DrawTextW(dc, label, entry.Label.Length, ref rect, 0x824);
            if (entry.Shortcut.Length != 0)
            {
                SetTextColor(dc, Muted);
                fixed (char* key = entry.Shortcut) DrawTextW(dc, key, entry.Shortcut.Length, ref rect, 0x826);
            }
            RestoreDC(dc, saved);
        }

        public void Dispose()
        {
            if (self.IsAllocated)
            {
                RemoveWindowSubclass(owner, &MenuProc, (nuint)GCHandle.ToIntPtr(self));
                self.Free();
            }
            if (font != 0) DeleteObject(font);
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private readonly struct MenuPoint(int x, int y) { public readonly int X = x, Y = y; }

    [DllImport("dwmapi")] private static extern int DwmSetWindowAttribute(nint hwnd, uint attribute, in uint value, uint size);
    [DllImport("user32")] private static extern bool SetMenuInfo(nint menu, in MenuInfo info);
    [DllImport("user32")] private static extern nint MonitorFromPoint(MenuPoint point, uint flags);
    [DllImport("shcore")] private static extern int GetDpiForMonitor(nint monitor, int type, out uint x, out uint y);
    [DllImport("user32")] private static extern int GetMenuItemCount(nint menu);
    [DllImport("user32", ExactSpelling = true)] private static extern bool GetMenuItemInfoW(nint menu, uint item, bool position, ref MenuItem info);
    [DllImport("user32", ExactSpelling = true)] private static extern bool SetMenuItemInfoW(nint menu, uint item, bool position, ref MenuItem info);
}
