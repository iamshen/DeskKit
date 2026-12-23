using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    private const uint FinishRename = 0x8047;
    private nint renameEdit, renameFont, renameError;
    private string? renamePath;

    private void BeginRename()
    {
        if (renameEdit != 0 || ItemRenameRequested is null || collapsed || dpi == 0) return;
        FenceItem item = items[selection];
        var cells = Cells();
        var (x, y) = cells.Origin(selection);
        y -= scroll;
        float bottom = height * 96f / dpi - FenceTokens.Padding;
        if (y + cells.Height <= cells.Top || y >= bottom) return;
        float available = cells.Width;
        if (list)
        {
            x += cells.Icon + FenceTokens.Padding;
            available -= cells.Icon + FenceTokens.Padding;
            available -= FenceDrawing.ListMetadataWidth(available);
        }
        float line = appearance.TextSize * 1.5f;
        float editHeight = list ? line + 4 : 2 * line + 4;
        y += list ? (cells.Height - editHeight) / 2 : cells.Icon + FenceTokens.Padding * 1.5f;
        y = Math.Clamp(y, cells.Top, Math.Max(cells.Top, bottom - editHeight));
        int Pixels(float value) => (int)Math.Round(value * dpi / 96);
        int left = Pixels(x), top = Pixels(y), size = Pixels(available);
        string name = Path.GetFileName(item.FullPath);
        const uint border = 0x00800000, autoHScroll = 0x80, multilineCenterScroll = 0x45;
        renameEdit = CreateWindowExW(0, "EDIT", name, Child | border | (list ? autoHScroll : multilineCenterScroll),
            left, top, size, Pixels(editHeight), Hwnd, 0, GetModuleHandleW(null), 0);
        if (renameEdit == 0 || !SetWindowSubclass(renameEdit, &RenameProc, 1, 0))
        {
            CloseRename();
            return;
        }
        renamePath = item.FullPath;
        rollup.Enter(Hwnd);
        renameFont = CreateFontW(-Pixels(appearance.TextSize), 0, 0, 0, 400, 0, 0, 0, 1, 0, 0, 0, 0,
            appearance.FontFamily == "default" ? "Segoe UI" : appearance.FontFamily);
        SendMessageW(renameEdit, 0x30, (nuint)renameFont, 0);
        SendMessageW(renameEdit, 0xC5, 255, 0);
        ShowWindow(renameEdit, 5);
        SetFocus(renameEdit);
        int dot = name.LastIndexOf('.');
        SendMessageW(renameEdit, 0xB1, 0, !item.Attributes.HasFlag(FileAttributes.Directory) && dot > 0 ? dot : name.Length);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint RenameProc(nint edit, uint message, nuint key, nint parameter, nuint id, nuint data)
    {
        nint parent = GetParent(edit);
        if (Windows.TryGetValue(parent, out var window) && window.renameEdit == edit)
        {
            if (message == 0x0100 && key is 13 or 27)
            {
                PostMessageW(parent, FinishRename, key == 13 ? 1u : 0u, edit);
                return 0;
            }
            if (message == 0x0102 && key is 13 or 27) return 0;
            // Defer destruction until EDIT has finished processing the focus change.
            if (message == 0x0008) PostMessageW(parent, FinishRename, 1, edit);
        }
        return DefSubclassProc(edit, message, key, parameter);
    }

    private void EndRename(bool commit)
    {
        char* text = stackalloc char[256];
        string name = new string(text, 0, GetWindowTextW(renameEdit, text, 256)).Trim();
        bool focused = GetFocus() == renameEdit;
        if (commit && renamePath is { } path && name.Length != 0 && name != Path.GetFileName(path))
        {
            string? error = ItemRenameRequested?.Invoke(path, name);
            if (disposed) return; // A layout change can recreate the fence.
            if (error is not null && focused)
            {
                if (renameError == 0)
                {
                    int padding = (int)(FenceTokens.Padding * dpi / 96);
                    int h = (int)(appearance.TextSize * 3.5f * dpi / 96);
                    int y = (int)(Cells().Top * dpi / 96);
                    Point origin = default;
                    ClientToScreen(renameEdit, ref origin);
                    ScreenToClient(Hwnd, ref origin);
                    if (origin.Y < y + h) y = height - h - padding;
                    renameError = CreateWindowExW(0, "STATIC", error, Child | 0x10000001,
                        padding, y, width - 2 * padding, h, Hwnd, 0, GetModuleHandleW(null), 0);
                    SendMessageW(renameError, 0x30, (nuint)renameFont, 1);
                }
                else SetWindowTextW(renameError, error);
                return;
            }
        }
        CloseRename();
        if (focused) SetFocus(Hwnd);
        Redraw();
    }

    private void CloseRename()
    {
        nint edit = renameEdit;
        renameEdit = 0;
        renamePath = null;
        if (edit != 0) DestroyWindow(edit);
        if (renameError != 0) DestroyWindow(renameError);
        if (renameFont != 0) DeleteObject(renameFont);
        renameFont = renameError = 0;
        if (!disposed) ResumeRollup();
    }

    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint hwnd, uint message, nuint wp, nint lp);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetWindowTextW(nint hwnd, char* text, int count);
    [DllImport("gdi32", ExactSpelling = true, CharSet = CharSet.Unicode)]
    private static extern nint CreateFontW(int height, int width, int angle, int orientation, int weight, uint italic,
        uint underline, uint strike, uint charset, uint output, uint clip, uint quality, uint pitch, string family);
}
