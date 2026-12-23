using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace DeskKit.Host.Rendering;

public sealed unsafe partial class DesktopFenceWindow
{
    private const int CollapseButtonId = 310, SettingsButtonId = 311, LockButtonId = 312, ViewButtonId = 313, SearchButtonId = 314, CategoryButtonId = 320, CategoryChoiceId = 325;
    private const uint HeaderFocusChanged = 0x8044;
    private const nuint HeaderFadeTimer = 0xF192;
    private const int HeaderFadeMilliseconds = 120;
    private nint collapseButton, settingsButton, lockButton, viewButton, searchButton, headerMouseWindow, categoryChoice;
    private nint[] headerButtons = [], categoryButtons = [];
    private readonly bool mappedSearch;
    private int headerLayoutWidth;
    private uint headerLayoutDpi;
    private float categoryLayoutTop = -1;
    private bool categoryVisible, categoryCompact;
    private bool headerActionsVisible;
    private long headerFadeStarted;
    private float headerOpacity, headerFadeStart, headerFadeTarget;

    private void CreateHeaderActions()
    {
        collapseButton = CreateHeaderButton(CollapseButtonId, collapsed ? "展开格子" : "收起格子");
        settingsButton = CreateHeaderButton(SettingsButtonId, "格子设置");
        lockButton = CreateHeaderButton(LockButtonId, "锁定格子");
        viewButton = CreateHeaderButton(ViewButtonId, list ? "切换到图标视图" : "切换到列表视图");
        if (mappedSearch) searchButton = CreateHeaderButton(SearchButtonId, "格内搜索");
        headerButtons = mappedSearch ? [collapseButton, searchButton, lockButton, viewButton, settingsButton] :
            [collapseButton, lockButton, viewButton, settingsButton];
        foreach (nint button in headerButtons) ActionHint.Attach(button);
        if (CategoryCount != 0)
        {
            categoryButtons = CategoryNames.Select((name, i) => CreateHeaderButton(CategoryButtonId + i, name)).ToArray();
            categoryChoice = CreateHeaderButton(CategoryChoiceId, "分类");
            UpdateCategoryNames();
        }
    }

    public bool CollapseActionFocused => collapseButton != 0 && GetFocus() == collapseButton;

    public void FocusCollapseAction()
    {
        if (headerActionsVisible)
            SetFocus(collapseButton);
    }

    private nint CreateHeaderButton(int id, string name)
    {
        // The stock button supplies its accessibility role, name and actions. Its visual is drawn by the fence.
        const uint ownerDrawButton = 0x0001000B; // WS_TABSTOP | BS_OWNERDRAW
        const uint transparentPaintOrder = 0x20; // WS_EX_TRANSPARENT
        nint control = CreateWindowExW(transparentPaintOrder, "BUTTON", name, Child | ownerDrawButton,
            0, 0, 0, 0, Hwnd, id, GetModuleHandleW(null), 0);
        if (control == 0 || !SetWindowSubclass(control, &HeaderButtonProc, 1, 0))
            throw new System.ComponentModel.Win32Exception();
        return control;
    }

    private void UpdateHeaderActions()
    {
        if (settingsButton == 0)
            return;

        var layout = new FenceHeaderActions(width * 96f / dpi, headerButtons.Length);
        bool resize = headerLayoutWidth != width || headerLayoutDpi != dpi;
        if (resize)
        {
            for (int index = 0; index < headerButtons.Length; index++)
                PositionHeaderButton(headerButtons[index], layout.Left(index), layout.ButtonWidth);
            (headerLayoutWidth, headerLayoutDpi) = (width, dpi);
        }

        bool visible = shown && layout.ButtonWidth >= FenceHeaderActions.MinimumWidth && rollup.EdgeStrip == FenceRollup.Side.None;
        if (visible != headerActionsVisible)
        {
            headerActionsVisible = visible;
            foreach (nint button in headerButtons) ShowWindow(button, visible ? 4 : 0);
        }
        if (categoryButtons.Length != 0)
        {
            float portion = width * 96f / dpi / categoryButtons.Length;
            float top = CategoryTop;
            bool compact = CompactCategoryLayout(width * 96f / dpi, appearance.TextSize);
            if (resize || top != categoryLayoutTop)
            {
                for (int index = 0; index < categoryButtons.Length; index++)
                {
                    int left = HeaderPixels(index * portion), right = HeaderPixels((index + 1) * portion);
                    SetWindowPos(categoryButtons[index], 0, left, HeaderPixels(top), right - left,
                        HeaderPixels(top + CategoryHeight) - HeaderPixels(top), 0x14);
                }
                SetWindowPos(categoryChoice, 0, 0, HeaderPixels(top), width,
                    HeaderPixels(top + CategoryHeight) - HeaderPixels(top), 0x14);
                categoryLayoutTop = top;
            }
            bool showCategories = shown && width > 0 && rollup.EdgeStrip == FenceRollup.Side.None &&
                height >= HeaderPixels(top + CategoryHeight);
            if (showCategories != categoryVisible || compact != categoryCompact)
            {
                bool hadFocus = CategoryFocusIndex() >= 0;
                (categoryVisible, categoryCompact) = (showCategories, compact);
                foreach (nint button in categoryButtons) ShowWindow(button, showCategories && !compact ? 4 : 0);
                ShowWindow(categoryChoice, showCategories && compact ? 4 : 0);
                if (hadFocus && shown)
                    SetFocus(!showCategories ? Hwnd : compact ? categoryChoice : categoryButtons[category]);
            }
        }
    }

    private void PositionHeaderButton(nint control, float left, float buttonWidth)
    {
        int x = HeaderPixels(left), right = HeaderPixels(left + buttonWidth);
        SetWindowPos(control, 0, x, HeaderPixels(FenceHeaderActions.Top), right - x,
            HeaderPixels(FenceHeaderActions.Top + FenceHeaderActions.Size) - HeaderPixels(FenceHeaderActions.Top), 0x14);
    }

    private int HeaderPixels(float dip) => (int)Math.Round(dip * dpi / 96);

    private void FadeHeaderActions(bool revealed)
    {
        if (settingsButton == 0)
            return;
        headerFadeStart = headerOpacity;
        headerFadeTarget = revealed ? 1 : 0;
        headerFadeStarted = Environment.TickCount64;
        if (SetTimer(Hwnd, HeaderFadeTimer, 16, 0) == 0)
            headerOpacity = headerFadeTarget;
    }

    private void TickHeaderFade()
    {
        float progress = Math.Clamp((Environment.TickCount64 - headerFadeStarted) / (float)HeaderFadeMilliseconds, 0, 1);
        headerOpacity = headerFadeStart + (headerFadeTarget - headerFadeStart) * progress;
        if (progress == 1)
            KillTimer(Hwnd, HeaderFadeTimer);
        Redraw();
    }

    private int HeaderFocusIndex()
    {
        if (!headerActionsVisible)
            return -1;
        nint focus = GetFocus();
        return Array.IndexOf(headerButtons, focus);
    }

    private void TrackHeaderMouse(nint control)
    {
        if (headerMouseWindow != control && GetCursorPos(out Point cursor) && rollup.Contains(Hwnd, cursor.X, cursor.Y))
        {
            TrackMouse leave = new() { Size = (uint)sizeof(TrackMouse), Flags = 2, Window = control };
            if (TrackMouseEvent(ref leave))
                headerMouseWindow = control;
        }
        SetHovered(true);
    }

    private void HeaderMouseLeft(nint control)
    {
        if (headerMouseWindow == control)
            headerMouseWindow = 0;
        if (!GetCursorPos(out Point cursor) || !rollup.Contains(Hwnd, cursor.X, cursor.Y))
        {
            SetHovered(false);
            Redraw();
        }
    }

    private bool InvokeHeaderButton(nint control)
    {
        if (categoryVisible && categoryCompact && control == categoryChoice)
        {
            ShowCategoryMenu();
            return true;
        }
        int categoryIndex = categoryVisible && !categoryCompact ? Array.IndexOf(categoryButtons, control) : -1;
        if (categoryIndex >= 0)
        {
            RestoreFilter(categoryIndex, filterText, SelectedPath);
            return true;
        }
        if (!headerActionsVisible)
            return false;
        if (control == collapseButton)
        {
            CollapseRequested?.Invoke();
            return true;
        }
        if (control == lockButton) { LockRequested?.Invoke(); return true; }
        if (control == viewButton) { ViewRequested?.Invoke(); return true; }
        if (control == searchButton && searchButton != 0) { SearchRequested?.Invoke(); return true; }
        if (control != settingsButton) return false;

        var layout = new FenceHeaderActions(width * 96f / dpi, headerButtons.Length);
        Point anchor = new() { X = HeaderPixels(layout.Left(headerButtons.Length - 1)), Y = HeaderPixels(FenceTokens.Header) };
        if (ClientToScreen(Hwnd, ref anchor))
            HeaderMenuRequested?.Invoke(anchor.X, anchor.Y);
        return true;
    }

    public int FocusedHeaderAction => HeaderFocusIndex();

    public void FocusHeaderAction(int index)
    {
        if (headerActionsVisible && index >= 0 && index < headerButtons.Length) SetFocus(headerButtons[index]);
    }

    private int CategoryFocusIndex()
    {
        nint focus = GetFocus();
        return categoryChoice != 0 && focus == categoryChoice ? category : Array.IndexOf(categoryButtons, focus);
    }

    private static bool IsHeaderControlId(nuint id) => id is >= CollapseButtonId and <= SearchButtonId ||
        id is >= CategoryButtonId and <= CategoryChoiceId;

    private void UpdateCategoryNames()
    {
        for (int i = 0; i < categoryButtons.Length; i++)
            SetWindowTextW(categoryButtons[i], CategoryNames[i] + (i == category ? "（已选中）" : ""));
        if (categoryChoice != 0)
            SetWindowTextW(categoryChoice, $"分类：{CategoryNames[category]}（展开选择）");
        if (searchButton != 0)
            SetWindowTextW(searchButton, filterText.Length == 0 ? "格内搜索" : $"格内搜索（{filterText}）");
    }

    private void MoveControlFocus(nint current, bool reverse)
    {
        nint[] activeCategories = !categoryVisible ? [] : categoryCompact ? [categoryChoice] : categoryButtons;
        nint[] controls = [Hwnd, .. (headerActionsVisible ? headerButtons : []), .. activeCategories];
        int index = Array.IndexOf(controls, current);
        SetFocus(controls[(index + (reverse ? controls.Length - 1 : 1)) % controls.Length]);
    }

    [UnmanagedCallersOnly(CallConvs = [typeof(CallConvStdcall)])]
    private static nint HeaderButtonProc(nint control, uint message, nuint key, nint parameter, nuint id, nuint data)
    {
        if (!Windows.TryGetValue(GetParent(control), out var window) || window.disposed)
            return DefSubclassProc(control, message, key, parameter);

        switch (message)
        {
            case 0x0084 when window.OnResizeEdge(parameter): // WM_NCHITTEST
                return -1; // HTTRANSPARENT: let the parent fence receive its resize edge.
            case 0x000F: // WM_PAINT
                ValidateRect(control, 0);
                return 0;
            case 0x0014: // WM_ERASEBKGND
                return 1;
            case 0x0317: // WM_PRINT
            case 0x0318: // WM_PRINTCLIENT
                return 0;
            case 0x0200: // WM_MOUSEMOVE
                window.TrackHeaderMouse(control);
                break;
            case 0x02A3: // WM_MOUSELEAVE
                window.HeaderMouseLeft(control);
                break;
            case 0x0007: // WM_SETFOCUS
            case 0x0008: // WM_KILLFOCUS
                PostMessageW(window.Hwnd, HeaderFocusChanged, 0, 0);
                break;
            case 0x0100 when key == 0x09 && GetKeyState(0x11) < 0: // Ctrl+Tab
                window.HandleTabMessage(message, key, parameter);
                return 0;
            case 0x0100 when key == 0x09: // Tab / Shift+Tab
                window.MoveControlFocus(control, GetKeyState(0x10) < 0);
                return 0;
            case 0x0100 when key == 0x0D: // Return; the stock button itself handles Space
                window.InvokeHeaderButton(control);
                return 0;
        }
        return DefSubclassProc(control, message, key, parameter);
    }

    [DllImport("user32", ExactSpelling = true)] private static extern bool ValidateRect(nint window, nint rectangle);
    [DllImport("user32", ExactSpelling = true)] private static extern nint GetFocus();
    [DllImport("user32", ExactSpelling = true)] private static extern bool SetWindowPos(nint window, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("comctl32", ExactSpelling = true, SetLastError = true)]
    private static extern bool SetWindowSubclass(nint window,
        delegate* unmanaged[Stdcall]<nint, uint, nuint, nint, nuint, nuint, nint> procedure, nuint id, nuint data);
    [DllImport("comctl32", ExactSpelling = true)] private static extern nint DefSubclassProc(nint window, uint message, nuint wParam, nint lParam);
}
