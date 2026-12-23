using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using DeskKit.Host.Desktop;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow : IDisposable
{
    public const string NativeClass = "DeskKit.DesktopFence";
    private const uint ExLayeredToolWindow = 0x00080080;
    private const uint Child = 0x40000000;
    private const uint Popup = 0x80000000;
    private const uint ItemsChanged = 0x8040;
    private const uint IconsReady = 0x8041;
    private const uint RetryIcons = 0x8046;
    private const uint BackdropMoved = 0x8043;
    private const uint DirectoryBatchStarting = 0x8042;
    private const nuint RenderIdleTimer = 0xF191;
    private const uint RenderIdleMilliseconds = 1000;
    private static readonly Dictionary<nint, DesktopFenceWindow> Windows = [];
    private static bool registered;

    private readonly FenceIconCache icons;
    private FenceDrawing? drawing;
    private long lastDrawingActivity;
    private string title;
    private readonly bool standalone;
    private readonly string? previewWallpaper;
    private FenceBackdrop? previewBackdrop;
    private uint previewBackdropDpi;
    private bool backdropMovePending;
    private readonly bool list;
    private readonly bool collapsed;
    private double requestedWidth;
    private double requestedHeight;
    private FenceAppearance appearance;
    private IReadOnlyList<FenceItem> items;
    private IReadOnlyList<FenceItem>? pendingItems;
    private nint dc, bitmap, previousBitmap, pixels;
    private int width, height;
    private uint dpi;
    private const nuint ScrollTimer = 0xD12A;
    private float scroll, scrollStart, scrollTarget;
    private long scrollStarted;
    private int hover = -1, selection = -1;
    private bool entered, disposed, shown;

    private readonly bool iconsOnly;

    public void SetVisible(bool visible)
    {
        shown = visible;
        ShowWindow(Hwnd, visible ? 4 : 0);
        if (visible)
        {
            ResumeRollup();
            Redraw();
        }
        else
        {
            rollup.Reset(Hwnd);
            icons.DiscardPrefetch();
            entered = false;
            hover = -1;
            headerMouseWindow = 0;
            headerOpacity = 0;
            KillTimer(Hwnd, HeaderFadeTimer);
            UpdateHeaderActions();
        }

        if (appearance.Opacity == 0)
        {
            if (visible)
                SetTimer(Hwnd, 1, 100, 0);
            else
                KillTimer(Hwnd, 1);
        }
    }

    public nint Hwnd { get; private set; }
    public bool HardwareTarget { get; private set; }
    public event Action<long, int, int>? FramePresented;
    public event Action<string>? ItemInvoked;
    public event Func<string, string, string?>? ItemRenameRequested;
    public event Action? BackRequested;
    public event Action<int, int>? HeaderMenuRequested;
    public event Action<uint>? HeaderCommandRequested;

    public DesktopFenceWindow(nint host, int screenX, int screenY, double logicalWidth, double logicalHeight,
        string title, IReadOnlyList<FenceItem> items, FenceAppearance appearance, Func<string[], Task<IReadOnlyDictionary<string, FenceIconPixels?>>> loadIcons,
        bool list = false, bool collapsed = false, bool initiallyVisible = true, string? previewWallpaper = null,
        Action<long, int, int>? framePresented = null, bool headerActions = false, bool iconsOnly = false, bool categoryFilters = false, bool mappedSearch = false)
    {
        this.iconsOnly = iconsOnly;
        this.title = title;
        this.items = allItems = items;
        this.categoryFilters = categoryFilters;
        this.mappedSearch = mappedSearch;
        this.appearance = appearance;
        this.list = list;
        this.collapsed = collapsed;
        this.previewWallpaper = previewWallpaper;
        requestedWidth = logicalWidth;
        requestedHeight = collapsed ? FenceTokens.Header : logicalHeight;
        standalone = host == 0;
        shown = initiallyVisible;
        FramePresented = framePresented;
        icons = new FenceIconCache(loadIcons);
        try
        {
            nint module = GetModuleHandleW(null);
            if (!registered)
            {
                fixed (char* windowClass = NativeClass)
                {
                    WindowClass wc = new()
                    {
                        Size = (uint)sizeof(WindowClass),
                        Style = 8, // CS_DBLCLKS
                        Module = module,
                        Procedure = &WindowProc,
                        Icon = WindowIcon.Large, SmallIcon = WindowIcon.Small, Name = windowClass,
                        Cursor = LoadCursorW(0, 32512)
                    };
                    if (RegisterClassExW(ref wc) == 0)
                        throw new Win32Exception();
                }
                registered = true;
            }

            nint parent = standalone ? 0 : GetParent(host);
            Point origin = new() { X = screenX, Y = screenY };
            if (!standalone && (parent == 0 || !ScreenToClient(parent, ref origin)))
                throw new InvalidOperationException("无法识别格子的桌面父层。");
            Hwnd = CreateWindowExW(ExLayeredToolWindow, NativeClass, title, standalone ? Popup : Child,
                origin.X, origin.Y, 1, 1, parent, 0, module, 0);
            if (Hwnd == 0)
                throw new Win32Exception();

            Windows.Add(Hwnd, this);
            if (headerActions)
                CreateHeaderActions();
            Render(waitForIcons: true);
            if (!standalone)
                DesktopManager.AttachDesktopWindow(Hwnd);
            if (initiallyVisible)
            {
                ShowWindow(Hwnd, 4); // SW_SHOWNOACTIVATE
                if (headerActions && GetCursorPos(out Point cursor) && rollup.Contains(Hwnd, cursor.X, cursor.Y))
                    SetHovered(true);
            }
            if (initiallyVisible && appearance.Opacity == 0)
                SetTimer(Hwnd, 1, 100, 0); // Transparent pixels cannot receive mouse messages.
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public void QueueDirectoryBatchStart()
    {
        nint window = Hwnd;
        if (window != 0)
            PostMessageW(window, DirectoryBatchStarting, 0, 0);
    }

    private void ApplySnapshot(IReadOnlyList<FenceItem> snapshot)
    {
        string? selectedPath = SelectedPath;
        icons.InvalidateRecent();
        allItems = snapshot;
        ApplyFilter(selectedPath, resetScroll: false, acceptPrefetch: true);
    }

    public void QueueItems(IReadOnlyList<FenceItem> snapshot)
    {
        Interlocked.Exchange(ref pendingItems, snapshot);
        nint window = Hwnd;
        if (window != 0)
            PostMessageW(window, ItemsChanged, 0, 0);
    }

    public void SetAppearance(FenceAppearance value)
    {
        if (appearance == value) return;
        if (appearance.TextSize != value.TextSize || appearance.FontFamily != value.FontFamily)
            ReleaseDrawingResources();
        appearance = value;
        if (shown && appearance.Opacity == 0) SetTimer(Hwnd, 1, 100, 0);
        else KillTimer(Hwnd, 1);
        Redraw();
    }

    public void ShowDirectory(string nextTitle, IReadOnlyList<FenceItem> snapshot)
    {
        Interlocked.Exchange(ref pendingItems, null);
        Interlocked.Exchange(ref pendingIconHint, null);
        icons.DiscardPrefetch();
        title = nextTitle;
        icons.InvalidateRecent();
        items = allItems = snapshot;
        filterText = "";
        UpdateCategoryNames();
        scroll = scrollStart = scrollTarget = 0;
        KillTimer(Hwnd, ScrollTimer);
        selection = -1;
        hover = -1;
        SetWindowTextW(Hwnd, TabCaption(nextTitle));
        Redraw();
    }

    public int RunPreview()
    {
        if (!standalone)
            throw new InvalidOperationException("独立格子需要在独立窗口中运行。");

        return RunPreviewLoop();
    }

    public static int RunPreviewLoop()
    {
        int result;
        while ((result = GetMessageW(out Message message, 0, 0, 0)) > 0)
        {
            TranslateMessage(ref message);
            DispatchMessageW(ref message);
        }
        return result < 0 ? 1 : 0;
    }

    public void SavePreview(Stream destination)
    {
        if (!standalone || Hwnd == 0)
            throw new InvalidOperationException("只有独立预览提供样式截图。");
        if (pixels == 0)
            Render(waitForIcons: true);

        // BITMAPV4 preserves the alpha channel and records sRGB masks for readers.
        const int headerBytes = 14 + 108;
        int imageBytes = checked(width * height * 4);
        using var writer = new BinaryWriter(destination, System.Text.Encoding.UTF8, leaveOpen: true);
        writer.Write((ushort)0x4D42);
        writer.Write(headerBytes + imageBytes);
        writer.Write(0);
        writer.Write(headerBytes);
        writer.Write(108);
        writer.Write(width);
        writer.Write(-height);
        writer.Write((ushort)1);
        writer.Write((ushort)32);
        writer.Write(3);
        writer.Write(imageBytes);
        writer.Write(0L);
        writer.Write(0L);
        writer.Write(0x00FF0000u);
        writer.Write(0x0000FF00u);
        writer.Write(0x000000FFu);
        writer.Write(0xFF000000u);
        writer.Write(0x73524742u);
        writer.Write(new byte[48]);

        using var row = System.Buffers.MemoryPool<byte>.Shared.Rent(width * 4);
        Span<byte> rgba = row.Memory.Span[..(width * 4)];
        for (int y = 0; y < height; y++)
        {
            new ReadOnlySpan<byte>((byte*)pixels + y * width * 4, width * 4).CopyTo(rgba);
            for (int x = 0; x < rgba.Length; x += 4)
            {
                int alpha = rgba[x + 3];
                if (alpha is <= 0 or >= 255)
                    continue;
                for (int channel = x; channel < x + 3; channel++)
                    rgba[channel] = (byte)Math.Min(255, (rgba[channel] * 255 + alpha / 2) / alpha);
            }
            writer.Write(rgba);
        }
    }

    private void SetSurfaceSize()
    {
        dpi = GetDpiForWindow(Hwnd);
        if (dpi == 0)
            throw new Win32Exception();
        int pixelWidth = Math.Max(1, (int)Math.Round(requestedWidth * dpi / 96));
        int pixelHeight = Math.Max(1, (int)Math.Round(requestedHeight * dpi / 96));
        if (iconsOnly)
        {
            var grid = new FenceCells((float)requestedWidth, (float)requestedHeight, appearance.IconSize,
                false, false, appearance.TextSize, appearance.GridSpacing);
            int rows = (items.Count + grid.Columns - 1) / grid.Columns;
            float needed = grid.Top + rows * grid.RowStride + FenceTokens.Padding;
            pixelHeight = rows == 0 ? 1 : Math.Min(pixelHeight, (int)Math.Ceiling(needed * dpi / 96));
        }
        EnsureBitmap(pixelWidth, pixelHeight);
    }

    private void WarmForDirectoryBatch()
    {
        if (drawing is not null || collapsed || !IsWindowVisible(Hwnd))
            return;
        try
        {
            SetSurfaceSize();
            drawing = new FenceDrawing(textSize: appearance.TextSize, fontFamily: appearance.FontFamily);
            drawing.Prepare(dc, width, height, dpi);
            SetGraphicsIdleTimer();
        }
        catch (Exception error) when (error is COMException or Win32Exception or InvalidOperationException)
        {
            ReleaseDrawingResources();
        }
    }

    private void Render(bool waitForIcons = false)
    {
        SetSurfaceSize();
        FenceCells cells = Cells();
        float maximum = cells.MaximumScroll(items.Count, height * 96f / dpi);
        scroll = Math.Min(scroll, maximum);
        scrollTarget = Math.Min(scrollTarget, maximum);
        var (first, last) = VisibleItemRange(cells);
        Task? pending = icons.Use(items, first, last);
        if (!waitForIcons && pending is not null)
            WatchIconCompletion(pending);

        drawing ??= new FenceDrawing(textSize: appearance.TextSize, fontFamily: appearance.FontFamily);
        try { Draw(waitForIcons); }
        catch (COMException error) when (error.HResult == unchecked((int)0x8899000C))
        {
            Draw(waitForIcons); // D2DERR_RECREATE_TARGET
        }
        Size size = new() { Width = width, Height = height };
        Point source = default;
        Blend blend = new() { SourceConstantAlpha = 255, AlphaFormat = 1 };
        if (!UpdateLayeredWindow(Hwnd, 0, null, &size, dc, &source, 0, ref blend, 2))
            throw new Win32Exception();
        UpdateHeaderActions();
        HardwareTarget = drawing!.HardwareTarget;
        SetGraphicsIdleTimer();
        if (FramePresented is { } present)
            present(System.Diagnostics.Stopwatch.GetTimestamp(), items.Count, icons.Visible.Values.Count(icon => icon is not null));
    }

    private void SetGraphicsIdleTimer()
    {
        lastDrawingActivity = Environment.TickCount64;
        SetTimer(Hwnd, RenderIdleTimer, RenderIdleMilliseconds, 0);
    }

    private void Draw(bool waitForIcons)
    {
        drawing!.Prepare(dc, width, height, dpi);
        if (icons.Complete(waitForIcons))
            PostMessageW(Hwnd, RetryIcons, 0, 0);
        int headerFocus = HeaderFocusIndex();
        drawing.Draw(width, height, dpi, filterText.Length == 0 ? title : $"{title} · {filterText}", items, appearance, icons, list, collapsed,
            scroll, hover, selection, entered || collapsed || rollup.IsClipped || headerFocus >= 0, TabStrip(), rollup.EdgeStrip,
            iconsOnly ? null : RenderBackdrop(), settingsButton != 0, headerOpacity, headerFocus, iconsOnly, headerButtons.Length, IsLocked, CategoryCount != 0 ? category : -1, CategoryFocusIndex());
    }

    private (FenceBackdrop Frame, int Left, int Top)? RenderBackdrop()
    {
        if (appearance.Material != FenceMaterial.Acrylic || appearance.Opacity is 0 or 1)
            return null;

        Point origin = default;
        if (!ClientToScreen(Hwnd, ref origin))
            return null;

        FenceBackdrop? backdrop = null;
        if (previewWallpaper is not null)
        {
            if (previewBackdropDpi != dpi)
            {
                previewBackdrop = FenceBackdrop.Preview(previewWallpaper, new(origin.X, origin.Y, width, height), dpi);
                previewBackdropDpi = dpi;
            }
            backdrop = previewBackdrop;
        }
        else
            backdrop = FenceBackdrop.Desktop(Hwnd, dpi);
        return backdrop is null ? null : (backdrop, origin.X, origin.Y);
    }

    private void EnsureBitmap(int pixelWidth, int pixelHeight)
    {
        if (dc == 0)
        {
            dc = CreateCompatibleDC(0);
            if (dc == 0) throw new Win32Exception();
        }
        if (bitmap != 0 && width == pixelWidth && height == pixelHeight)
            return;
        BitmapHeader info = new()
        {
            Size = (uint)sizeof(BitmapHeader),
            Width = pixelWidth,
            Height = -pixelHeight,
            Planes = 1,
            BitCount = 32
        };
        nint newBitmap = CreateDIBSection(dc, ref info, 0, out nint newPixels, 0, 0);
        if (newBitmap == 0)
            throw new Win32Exception();
        nint old = SelectObject(dc, newBitmap);
        if (old == 0 || old == -1)
        {
            DeleteObject(newBitmap);
            throw new Win32Exception();
        }
        if (bitmap == 0)
            previousBitmap = old;
        else
            DeleteObject(bitmap);
        bitmap = newBitmap;
        pixels = newPixels;
        (width, height) = (pixelWidth, pixelHeight);
    }

    private FenceCells Cells() => new(width * 96f / dpi, height * 96f / dpi, appearance.IconSize, list, TabStrip().HasValue, appearance.TextSize, appearance.GridSpacing, CategoryCount != 0);

    private void ScrollWheel(short delta)
    {
        if (collapsed || dpi == 0 || delta == 0) return;
        var layout = Cells();
        float next = Math.Clamp(scrollTarget - delta / 120f * layout.RowStride, 0,
            layout.MaximumScroll(items.Count, height * 96f / dpi));
        if (next == scrollTarget) return;
        scrollStart = scroll;
        scrollTarget = next;
        scrollStarted = Environment.TickCount64;
        hover = -1;
        if (SetTimer(Hwnd, ScrollTimer, 16, 0) == 0)
        {
            scroll = next;
            Redraw();
        }
    }

    private void AdvanceScroll()
    {
        float t = Math.Clamp((Environment.TickCount64 - scrollStarted) / 120f, 0, 1);
        scroll = t >= 1 ? scrollTarget : scrollStart + (scrollTarget - scrollStart) * (t * (2 - t));
        if (t >= 1) KillTimer(Hwnd, ScrollTimer);
        Redraw();
    }

    private int Hit(nint packed) => Hit(MousePoint(packed));

    private int Hit(Point point)
    {
        int index = FileSlot(point);
        return index < items.Count ? index : -1;
    }

    private int FileSlot(Point point, bool allowGap = false)
    {
        if (collapsed || dpi == 0)
            return -1;
        var layout = Cells();
        float x = point.X * 96f / dpi - FenceTokens.Padding;
        float y = point.Y * 96f / dpi - layout.Top;
        if (x < 0 || y < 0 || x >= layout.ColumnStride * layout.Columns || y + layout.Top >= height * 96f / dpi - FenceTokens.Padding)
            return -1;
        y += scroll;
        if (!allowGap && (x % layout.ColumnStride >= layout.Width || y % layout.RowStride >= layout.Height))
            return -1;
        return (int)(y / layout.RowStride) * layout.Columns + (int)(x / layout.ColumnStride);
    }

    private void Redraw()
    {
        try { Render(); }
        catch (Exception error) when (error is COMException or Win32Exception or InvalidOperationException)
        {
            // Keep the last presented frame until the next invalidation.
        }
    }

    public void Dispose()
    {
        if (disposed)
            return;
        disposed = true;
        nint window = Hwnd;
        if (window != 0)
        {
            CloseRename();
            rollup.Reset(window);
            DesktopManager.DetachDesktopWindow(window);
            DestroyWindow(window);
            Windows.Remove(window);
            Hwnd = 0;
        }
        ReleaseDrawingResources();
    }

    private void ReleaseDrawingResources()
    {
        drawing?.Dispose();
        drawing = null;
        if (dc == 0)
            return;
        if (bitmap != 0)
        {
            SelectObject(dc, previousBitmap);
            DeleteObject(bitmap);
        }
        DeleteDC(dc);
        dc = 0;
        bitmap = 0;
        previousBitmap = 0;
        pixels = 0;
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint WindowProc(nint hwnd, uint message, nuint wParam, nint lParam)
    {
        if (!Windows.TryGetValue(hwnd, out var window))
            return DefWindowProcW(hwnd, message, wParam, lParam);

        if (window.HandleFileDrag(message, wParam, lParam) || window.HandleRollupMessage(message, wParam, lParam) ||
            window.HandlePositionMessage(message, wParam, lParam) || window.HandleTabMessage(message, wParam, lParam))
            return 0;

        switch (message)
        {
            case FinishRename when lParam == window.renameEdit && lParam != 0:
                window.EndRename(wParam != 0);
                return 0;
            case 0x020A when window.renameEdit != 0:
                return 0;
            case 0x0020 when window.SetPositionCursor(wParam, lParam): // WM_SETCURSOR
                return 1;
            case 0x0010: // WM_CLOSE
                if (window.standalone)
                    PostQuitMessage(0);
                return 0;
            case 0x001A: // WM_SETTINGCHANGE
                FenceBackdrop.InvalidateDesktop();
                window.Redraw();
                break;
            case 0x0003: // WM_MOVE
                if (window.appearance.Material == FenceMaterial.Acrylic && !window.backdropMovePending)
                    window.backdropMovePending = PostMessageW(hwnd, BackdropMoved, 0, 0);
                break;
            case BackdropMoved:
                window.backdropMovePending = false;
                window.Redraw();
                return 0;
            case 0x031A: // WM_THEMECHANGED
            case 0x02E0: // WM_DPICHANGED
            case 0x02E3: // WM_DPICHANGED_AFTERPARENT
                window.Redraw();
                break;
            case ItemsChanged:
                if (Interlocked.Exchange(ref window.pendingItems, null) is { } snapshot)
                    window.ApplySnapshot(snapshot);
                return 0;
            case 0x0200: // WM_MOUSEMOVE
                if (window.settingsButton != 0)
                    window.TrackHeaderMouse(hwnd);
                else
                    window.SetHovered(true);
                int hovered = window.Hit(lParam);
                if (hovered != window.hover)
                {
                    window.hover = hovered;
                    window.Redraw();
                }
                break;
            case DirectoryBatchStarting:
                window.WarmForDirectoryBatch();
                return 0;
            case DirectoryIconHint:
                window.PrefetchVisibleIcon();
                return 0;
            case IconsReady:
                if (window.icons.HasCompleted)
                    window.Redraw();
                return 0;
            case RetryIcons:
                window.Redraw();
                return 0;
            case 0x0113 when wParam == RenderIdleTimer:
                if (Environment.TickCount64 - window.lastDrawingActivity >= RenderIdleMilliseconds)
                {
                    KillTimer(hwnd, RenderIdleTimer);
                    window.ReleaseDrawingResources();
                }
                return 0;
            case 0x0113 when wParam == 1: // WM_TIMER for an invisible background
                if (GetCursorPos(out Point cursor))
                {
                    bool inside = window.rollup.Contains(hwnd, cursor.X, cursor.Y);
                    if (inside != window.entered)
                    {
                        window.SetHovered(inside);
                        window.Redraw();
                    }
                }
                return 0;
            case 0x02A3: // WM_MOUSELEAVE
                if (window.settingsButton != 0)
                    window.HeaderMouseLeft(hwnd);
                else
                {
                    window.SetHovered(false);
                    window.Redraw();
                }
                break;
            case 0x0201: // WM_LBUTTONDOWN
                SetFocus(hwnd);
                window.selection = window.Hit(lParam);
                window.ArmFileDrag(window.selection, lParam);
                window.Redraw();
                break;
            case 0x0203: // WM_LBUTTONDBLCLK
                int index = window.Hit(lParam);
                if (index >= 0)
                    window.ItemInvoked?.Invoke(window.items[index].FullPath);
                return 0;
            case 0x0100 when wParam == 0x09 && (window.headerActionsVisible || window.categoryVisible): // WM_KEYDOWN / Tab
                window.MoveControlFocus(window.Hwnd, GetKeyState(0x10) < 0);
                return 0;
            case 0x0100 when wParam == 0x71 && (lParam & (1 << 30)) == 0 && // F2, first press
                GetKeyState(0x10) >= 0 && GetKeyState(0x11) >= 0 && window.SelectedPath is not null:
                window.BeginRename();
                return 0;
            case 0x0100 when wParam == 0x46 && GetKeyState(0x11) < 0 && window.SearchRequested is not null:
                window.SearchRequested.Invoke();
                return 0;
            case 0x0100 when wParam == 0x08: // WM_KEYDOWN / VK_BACK
            case 0x0104 when wParam == 0x25: // WM_SYSKEYDOWN / VK_LEFT
                if (window.BackRequested is not null)
                {
                    window.BackRequested();
                    return 0;
                }
                break;
            case 0x007B: // WM_CONTEXTMENU
                if (window.ShowContextMenu(lParam))
                    return 0;
                break;
            case 0x002B when IsHeaderControlId(wParam): // WM_DRAWITEM
                return 1; // Visuals are drawn on the fence surface.
            case 0x0111 when lParam != 0 && IsHeaderControlId(wParam):
                if (window.InvokeHeaderButton(lParam))
                    return 0;
                break;
            case HeaderFocusChanged:
                window.Redraw();
                return 0;
            case 0x0113 when wParam == HeaderFadeTimer:
                window.TickHeaderFade();
                return 0;
            case 0x0111 when lParam == 0: // WM_COMMAND from a native menu
                window.HeaderCommandRequested?.Invoke((uint)wParam & 0xffff);
                return 0;
            case 0x020A: // WM_MOUSEWHEEL
                window.ScrollWheel(unchecked((short)(wParam >> 16)));
                return 0;
            case 0x0113 when wParam == ScrollTimer:
                window.AdvanceScroll();
                return 0;
        }

        return DefWindowProcW(hwnd, message, wParam, lParam);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WindowClass
    {
        public uint Size, Style;
        public delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nint> Procedure;
        public int ClassExtra, WindowExtra;
        public nint Module, Icon, Cursor, Background, Menu;
        public char* Name;
        public nint SmallIcon;
    }

    [StructLayout(LayoutKind.Sequential)] private struct Message { public nint Window; public uint Id; public nuint WParam; public nint LParam; public uint Time; public Point Point; public uint Reserved; }
    [StructLayout(LayoutKind.Sequential)] private struct Point { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] private struct Size { public int Width, Height; }
    [StructLayout(LayoutKind.Sequential)] private struct Blend { public byte Operation, Flags, SourceConstantAlpha, AlphaFormat; }
    [StructLayout(LayoutKind.Sequential)] private struct TrackMouse { public uint Size, Flags; public nint Window; public uint HoverTime; }
    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapHeader
    {
        public uint Size;
        public int Width, Height;
        public ushort Planes, BitCount;
        public uint Compression, SizeImage;
        public int XPelsPerMeter, YPelsPerMeter;
        public uint ColorsUsed, ColorsImportant;
    }

    [DllImport("kernel32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern nint GetModuleHandleW(string? name);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)] private static extern ushort RegisterClassExW(ref WindowClass wc);
    [DllImport("user32", ExactSpelling = true)] private static extern nint LoadCursorW(nint instance, nint cursor);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)] private static extern nint CreateWindowExW(uint exStyle, string name, string title, uint style, int x, int y, int width, int height, nint parent, nint menu, nint module, nint param);
    [DllImport("user32", ExactSpelling = true)] private static extern nint DefWindowProcW(nint hwnd, uint message, nuint wParam, nint lParam);
    [DllImport("user32", ExactSpelling = true)] private static extern bool DestroyWindow(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetParent(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern bool ScreenToClient(nint hwnd, ref Point point);
    [DllImport("user32", ExactSpelling = true)] private static extern bool ClientToScreen(nint hwnd, ref Point point);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SetFocus(nint hwnd);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true)] private static extern bool SetWindowTextW(nint hwnd, string title);
    [DllImport("user32", ExactSpelling = true)] private static extern uint GetDpiForWindow(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern bool ShowWindow(nint hwnd, int command);
    [DllImport("user32", ExactSpelling = true)] private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32", ExactSpelling = true)] private static extern nuint SetTimer(nint hwnd, nuint id, uint period, nint callback);
    [DllImport("user32", ExactSpelling = true)] private static extern bool KillTimer(nint hwnd, nuint id);
    [DllImport("user32", ExactSpelling = true)] private static extern bool GetCursorPos(out Point cursor);
    [DllImport("user32", ExactSpelling = true)] private static extern bool TrackMouseEvent(ref TrackMouse tracking);
    [DllImport("user32", ExactSpelling = true)] private static extern void PostQuitMessage(int exit);
    [DllImport("user32", ExactSpelling = true)] private static extern bool PostMessageW(nint hwnd, uint message, nuint wParam, nint lParam);
    [DllImport("user32", ExactSpelling = true)] private static extern int GetMessageW(out Message message, nint hwnd, uint min, uint max);
    [DllImport("user32", ExactSpelling = true)] private static extern bool TranslateMessage(ref Message message);
    [DllImport("user32", ExactSpelling = true)] private static extern nint DispatchMessageW(ref Message message);
    [DllImport("user32", ExactSpelling = true, SetLastError = true)]
    private static extern bool UpdateLayeredWindow(nint hwnd, nint dest, Point* destPoint, Size* size, nint src, Point* srcPoint, uint colorKey, ref Blend blend, uint flags);
    [DllImport("gdi32", ExactSpelling = true, SetLastError = true)] private static extern nint CreateCompatibleDC(nint old);
    [DllImport("gdi32", ExactSpelling = true, SetLastError = true)] private static extern nint CreateDIBSection(nint dc, ref BitmapHeader header, uint colors, out nint bits, nint section, uint offset);
    [DllImport("gdi32", ExactSpelling = true)] private static extern nint SelectObject(nint dc, nint obj);
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool DeleteObject(nint obj);
    [DllImport("gdi32", ExactSpelling = true)] private static extern bool DeleteDC(nint dc);
}
