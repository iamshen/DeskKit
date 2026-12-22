using System.ComponentModel;
using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort RestoreNativeDesktopId = 149;
    private const ushort NoteHotkeyLabelId = 151, NoteHotkeyFieldId = 152;
    private const ushort VisibilityHotkeyLabelId = 153, VisibilityHotkeyFieldId = 154;
    private const int NavigationId = 112, NavigationLabelId = 113, PageTitleId = 114, GeneralHeadingId = 115, BackupLabelId = 137;
    private const int AppearanceThemeId = 116, AppearanceIconSizeId = 117, RulesStateId = 118;
    private const nuint PageSelectionChanged = (1u << 16) | NavigationId; // LBN_SELCHANGE
    private const ushort AppearanceButtonId = 391, WidgetsButtonId = 392, AboutVersionId = 393, AboutStorageId = 394;
    private static readonly string[] PageNames = ["常用", "桌面整理", "快捷搜索", "关于", "外观与格子", "轻办公组件"];
    private const int GeneralPage = 0, RulesPage = 1, SearchPage = 2, AboutPage = 3, AppearancePage = 4, WidgetsPage = 5;
    private const uint Child = 0x40000000, Visible = 0x10000000, Tab = 0x10000;
    private int selectedPage = -1;
    private int createdPages = 1 << GeneralPage;

    private NativeDialogTemplate BuildInitialDialog()
    {
        int count = 20 + (tray?.HasDesktopMenu == true ? 1 : 0) + (tray?.HasDesktopHost == true ? 1 : 0);
        var template = new NativeDialogTemplate("设置中心", 350, 242, (ushort)count);
        template.Item(8, 9, 0, 0, NavigationLabelId, 0x82, "设置类别", Child | Visible);
        // LBS_OWNERDRAWFIXED | LBS_HASSTRINGS keeps the native list's accessible item names.
        template.Item(6, 9, 98, 199, NavigationId, 0x83, "", Child | Visible | Tab | 1 | 0x10 | 0x40);
        template.Item(122, 9, 218, 13, GeneralHeadingId, 0x82, "启动与桌面", Child);
        template.Item(122, 9, 150, 15, PageTitleId, 0x82, "", Child);

        // Native dialog units. Keep child order identical to the visual reading order.
        template.Item(122, 24, 218, 16, 104, 0x80, "登录 Windows 时启动 DeskKit", Child | Tab | 3);
        template.Item(122, 41, 218, 16, ConflictDetectionSettingId, 0x80, "启动时检测软件冲突", Child | Tab | 3);
        if (tray?.HasDesktopMenu == true)
            template.Item(122, 58, 218, 16, DesktopMenuSettingId, 0x80, "桌面右键菜单集成", Child | Tab | 3);
        template.Item(122, 75, 218, 16, DesktopDoubleClickId, 0x80, "双击桌面空白处切换图标显示", Child | Tab | 3);
        template.Item(133, 92, 207, 16, DoubleClickWidgetsId, 0x80, "同时隐藏便签、待办和月历", Child | Tab | 3);
        template.Item(122, 116, 104, 17, AppearanceButtonId, 0x80, PageNames[AppearancePage], Child | Tab);
        template.Item(236, 116, 104, 17, WidgetsButtonId, 0x80, PageNames[WidgetsPage], Child | Tab);

        template.Item(224, 145, 116, 13, PortableModeId, 0x82,
            portableMode switch { true => "便携模式已启用", false => "便携模式已关闭", _ => "" }, Child | 2);
        template.Item(122, 143, 90, 15, DataDirectoryLabelId, 0x82, "数据目录", Child);
        template.Item(122, 163, 151, 13, DataDirectoryId, 0x81, directory, Child | Tab | 0x880);
        template.Item(279, 159, 61, 17, OpenDataDirectoryId, 0x80, "打开目录", Child | Tab);
        template.Item(122, 184, 92, 14, BackupLabelId, 0x82, "布局与规则备份", Child);
        template.Item(216, 182, 59, 17, ExportLayoutBackupId, 0x80, "导出备份…", Child | Tab);
        template.Item(281, 182, 59, 17, ImportLayoutBackupId, 0x80, "导入备份…", Child | Tab);
        template.Item(122, 200, 218, 12, LayoutBackupStatusId, 0x82, "", Child);
        if (tray?.HasDesktopHost == true)
            template.Item(8, 219, 98, 17, RestoreNativeDesktopId, 0x80, DesktopMenuActions.ExitLabel, Child | Tab);
        template.Item(236, 219, 49, 17, 1, 0x80, "保存", Child | Visible | Tab | 1);
        template.Item(291, 219, 49, 17, 2, 0x80, "取消", Child | Visible | Tab);
        return template;
    }

    private static void CreateAppearancePage(PageItems controls)
    {
        InitializeSliderClass();
        controls.Item(282, 7, 58, 18, RestoreAppearanceId, "Button", "恢复默认", Child | Tab);
        // One setting per row, with the value column aligned throughout.
        controls.Item(122, 33, 94, 14, AppearanceThemeId, "Static", "格子主题", Child);
        controls.Item(222, 31, 118, 85, ThemeModeId, "ComboBox", "", Child | Tab | 0x200003);
        controls.Item(122, 52, 94, 14, MaterialLabelId, "Static", "材质", Child);
        controls.Item(222, 50, 118, 60, MaterialId, "ComboBox", "", Child | Tab | 0x200003);
        controls.Item(122, 71, 94, 14, 244, "Static", "默认格子配色", Child);
        controls.Item(222, 69, 118, 180, PaletteId, "ComboBox", "", Child | Tab | 0x200003);
        controls.Item(122, 90, 94, 14, AppearanceIconSizeId, "Static", "全局图标大小", Child);
        controls.Item(222, 88, 118, 85, IconSizeId, "ComboBox", "", Child | Tab | 0x200003);

        controls.Item(122, 114, 65, 14, 247, "Static", "外框圆角（DIP）", Child);
        controls.Item(192, 112, 34, 16, CornerRadiusId, "Edit", "", Child | Tab | 0x2080, 0x200);
        controls.Item(236, 114, 58, 14, 251, "Static", "贴边触发距离", Child);
        controls.Item(294, 112, 46, 64, EdgeDistanceId, "ComboBox", "", Child | Tab | 0x200003);
        controls.Item(122, 134, 94, 14, 249, "Static", "自动折叠延迟", Child);
        controls.Item(222, 132, 118, 65, DelayId, "ComboBox", "", Child | Tab | 0x200003);

        controls.Item(122, 151, 104, 12, 253, "Static", "格子字号", Child);
        controls.Item(122, 164, 104, 64, TextSizeId, "ComboBox", "", Child | Tab | 0x200003);
        controls.Item(236, 151, 104, 12, 255, "Static", "格子字体", Child);
        controls.Item(236, 164, 104, 64, FontFamilyId, "ComboBox", "", Child | Tab | 0x200003);
        controls.Item(122, 180, 218, 12, 240, "Static", "全局不透明度（0–100%，留空使用主题默认值）", Child);
        controls.Item(122, 193, 65, 16, 241, "Edit", "", Child | Tab | 0x80, 0x200);
        controls.Item(190, 193, 150, 16, SliderId, "msctls_trackbar32", "全局不透明度", Child | Tab | 0x10);
    }

    private static void CreateRulesPage(PageItems controls)
    {
        controls.Item(122, 29, 108, 16, RuleAutomaticId, "Button", "新文件自动归类", Child | Tab | 3);
        controls.Item(236, 32, 104, 12, RulesStateId, "Static", "", Child);

        controls.Item(122, 52, 218, 14, RuleExclusionLabelId, "Static", "排除文件名（通配符，每行一个）", Child);
        controls.Item(122, 68, 218, 38, RuleExclusionId, "Edit", "", Child | Tab | 0x002010c4, 0x200);

        controls.Item(122, 116, 218, 14, RuleListLabelId, "Static", "自定义规则（从上到下优先匹配）", Child);
        controls.Item(122, 132, 218, 64, RuleListId, "ListBox", "", Child | Tab | 0x00200101, 0x200);
        controls.Item(122, 200, 40, 17, AddRuleId, "Button", "新增…", Child | Tab);
        controls.Item(166, 200, 40, 17, EditRuleId, "Button", "编辑…", Child | Tab);
        controls.Item(210, 200, 40, 17, DeleteRuleId, "Button", "删除", Child | Tab);
        controls.Item(258, 200, 39, 17, MoveRuleUpId, "Button", "上移", Child | Tab);
        controls.Item(301, 200, 39, 17, MoveRuleDownId, "Button", "下移", Child | Tab);
    }

    private static void CreateWidgetsPage(PageItems controls)
    {
        controls.Item(122, 30, 218, 16, 101, "Button", "显示农历与节气", Child | Tab | 3);
        controls.Item(122, 47, 218, 16, 102, "Button", "显示节假日和调休上班标记", Child | Tab | 3);

        controls.Item(122, 70, 218, 16, TodoFoldId, "Button", "自动折叠已完成待办", Child | Tab | 3);
        controls.Item(122, 87, 218, 16, ReminderSoundId, "Button", "提醒提示音", Child | Tab | 3);

        controls.Item(122, 111, 104, 12, NoteDefaultColorLabelId, "Static", "默认便签配色", Child);
        controls.Item(122, 125, 104, 105, NoteDefaultColorId, "ComboBox", "", Child | Tab | 0x200003);
        controls.Item(236, 111, 104, 12, NoteDefaultSizeLabelId, "Static", "默认便签字号", Child);
        controls.Item(236, 125, 104, 105, NoteDefaultSizeId, "ComboBox", "", Child | Tab | 0x200003);

        controls.Item(122, 151, 218, 14, 200, "Static", "轻办公同步目录", Child);
        controls.Item(122, 167, 156, 16, SyncFolderId, "Edit", "", Child | Tab | 0x80, 0x200);
        controls.Item(285, 167, 55, 16, PickFolderId, "Button", "选择目录…", Child | Tab);
        controls.Item(122, 189, 67, 17, SynchronizeId, "Button", "立即同步", Child | Tab);
        controls.Item(195, 186, 145, 27, SyncStatusId, "Static", "", Child);
    }

    private void CreateSearchPage(PageItems controls)
    {
        bool hasSearch = tray?.HasSearch == true;
        bool canRebuild = hasSearch && search is not null;
        bool noteHotkey = tray?.CanConfigureNoteHotkey == true;
        bool visibilityHotkey = tray?.CanConfigureVisibilityHotkey == true;
        short row = 29;
        if (hasSearch)
        {
            controls.Item(122, (short)(row + 2), 124, 14, 105, "Static", "快捷搜索组合键", Child);
            controls.Item(252, row, 88, 16, 106, "Edit", tray!.SearchShortcut, Child | Tab | 0x80, 0x200);
            row += 21;
        }
        if (noteHotkey)
        {
            controls.Item(122, (short)(row + 2), 124, 14, NoteHotkeyLabelId, "Static", "新建便签（留空停用）", Child);
            controls.Item(252, row, 88, 16, NoteHotkeyFieldId, "Edit", tray!.NewNoteShortcut, Child | Tab | 0x80, 0x200);
            row += 21;
        }
        if (visibilityHotkey)
        {
            controls.Item(122, (short)(row + 2), 124, 14, VisibilityHotkeyLabelId, "Static", DesktopMenuActions.ToggleVisibilityLabel + "（留空停用）", Child);
            controls.Item(252, row, 88, 16, VisibilityHotkeyFieldId, "Edit", tray!.VisibilityShortcut, Child | Tab | 0x80, 0x200);
            row += 21;
        }
        if (hasSearch)
        {
            row += 7;
            controls.Item(122, row, 218, 16, 109, "Button", "优先使用 Everything", Child | Tab | 3);
            controls.Item(122, (short)(row + 25), 218, 14, 107, "Static", "本地索引目录（每行一个，留空关闭）", Child);
            controls.Item(122, (short)(row + 41), 218, 43, 108, "Edit", string.Join(Environment.NewLine, roots), Child | Tab | 0x002010c4, 0x200);
            if (canRebuild)
            {
                controls.Item(122, (short)(row + 90), 87, 18, RebuildId, "Button", "重建本地索引", Child | Tab);
                controls.Item(215, (short)(row + 90), 125, 25, RebuildStatusId, "Static", "", Child);
            }
        }
    }
    private void InitializeNavigation(nint hwnd)
    {
        nint navigation = GetDlgItem(hwnd, NavigationId);
        SendMessageW(navigation, 0x1A0, 0, (nint)(36 * GetDpiForWindow(hwnd) / 96)); // LB_SETITEMHEIGHT
        for (int page = GeneralPage; page <= AboutPage; page++)
            SendListText(navigation, 0x180, 0, PageNames[page]); // LB_ADDSTRING
        SendMessageW(navigation, 0x186, 0, 0); // LB_SETCURSEL
        ShowSelectedPage(hwnd);
    }

    private void ShowSelectedPage(nint hwnd)
    {
        int page = (int)SendMessageW(GetDlgItem(hwnd, NavigationId), 0x188, 0, 0); // LB_GETCURSEL
        if ((uint)page <= AboutPage)
            ShowPage(hwnd, page);
    }

    private void ShowPage(nint hwnd, int page)
    {
        if (page == selectedPage)
            return;

        try
        {
            CreatePage(hwnd, page);
        }
        catch (Win32Exception)
        {
            SendMessageW(GetDlgItem(hwnd, NavigationId), 0x186, selectedPage > AboutPage ? nuint.MaxValue : unchecked((nuint)selectedPage), 0);
            throw;
        }
        foreach (int control in PageControls(selectedPage))
        {
            nint item = GetDlgItem(hwnd, control);
            if (item != 0)
                ShowWindow(item, 0);
        }
        selectedPage = page;
        InvalidateRect(GetDlgItem(hwnd, NavigationId), 0, true);
        if (page > AboutPage)
        {
            // Clear the selection so clicking 常用 again returns from a detail page.
            nint navigation = GetDlgItem(hwnd, NavigationId);
            SendMessageW(navigation, 0x186, nuint.MaxValue, 0);
            SendMessageW(hwnd, 0x28, (nuint)navigation, 1); // WM_NEXTDLGCTL
        }
        nint title = GetDlgItem(hwnd, PageTitleId);
        SetWindowTextW(title, PageNames[page]);
        ApplyHeadingFonts(hwnd);
        ShowWindow(title, page > AboutPage ? 8 : 0);
        if (page == GeneralPage)
        {
            InitializeDesktopDoubleClick(hwnd);
            InitializeDesktopMenu(hwnd);
        }
        if (page == AppearancePage)
            ShowAppearanceStatus(hwnd);
        if (page == RulesPage)
            ShowRulesPolicy(hwnd);
        foreach (int control in PageControls(page))
        {
            nint item = GetDlgItem(hwnd, control);
            if (item != 0)
                ShowWindow(item, 8); // Preserve keyboard focus on the navigation list.
        }
    }

    private bool HasPage(int page) => (createdPages & (1 << page)) != 0;

    private void CreatePage(nint hwnd, int page)
    {
        if (HasPage(page))
            return;

        var controls = new PageItems(hwnd, GetDlgItem(hwnd, PageTitleId), page <= AboutPage ? 20 : 0);
        try
        {
            switch (page)
            {
                case AboutPage:
                    var version = typeof(SettingsCenter).Assembly.GetName().Version;
                    controls.Item(122, 29, 218, 26, AboutVersionId, "Static", $"DeskKit  {version?.ToString(3)}", Child);
                    controls.Item(122, 61, 218, 49, AboutStorageId, "Static", "无需账户即可使用全部功能。\r\n\r\n便签、待办和日程保存在本机，可在常用页打开数据目录。", Child);
                    break;
                case AppearancePage:
                    CreateAppearancePage(controls);
                    break;
                case RulesPage:
                    CreateRulesPage(controls);
                    break;
                case WidgetsPage:
                    CreateWidgetsPage(controls);
                    InitializeWidgets(hwnd);
                    break;
                case SearchPage:
                    CreateSearchPage(controls);
                    if (GetDlgItem(hwnd, 109) != 0)
                        CheckDlgButton(hwnd, 109, preferEverything ? 1u : 0u);
                    break;
            }
        }
        catch (Win32Exception)
        {
            foreach (int control in PageControls(page))
            {
                nint item = GetDlgItem(hwnd, control);
                if (item != 0)
                    DestroyWindow(item);
            }
            throw;
        }
        createdPages |= 1 << page;
    }

    private ref struct PageItems(nint dialog, nint previous, int titleOffset)
    {
        private readonly nint font = SendMessageW(dialog, 0x31, 0, 0); // WM_GETFONT

        internal void Item(short x, short y, short width, short height, ushort id, string className, string title,
            uint style, uint extended = 0)
        {
            var rect = new DialogRect { Left = x, Top = y - titleOffset, Right = width, Bottom = height };
            if (!MapDialogRect(dialog, ref rect))
                throw new Win32Exception();

            const uint noParentNotify = 4;
            nint item = CreateWindowExW(extended | noParentNotify, className, title, style, rect.Left, rect.Top,
                rect.Right, rect.Bottom, dialog, id, GetModuleHandleW(null), 0);
            if (item == 0)
                throw new Win32Exception();

            SendMessageW(item, 0x30, (nuint)font, 0); // WM_SETFONT
            if (className == "ComboBox")
                SetComboItemHeight(item);
            NativeControls.AttachControl(item);
            // The native dialog finds labels and tab stops by child window order.
            const uint keepPositionSizeAndFocus = 0x13;
            if (!SetWindowPos(item, previous, 0, 0, 0, 0, keepPositionSizeAndFocus))
                throw new Win32Exception();
            previous = item;
        }
    }

    private static void SetComboItemHeight(nint combo)
    {
        // The lazily created combo starts with the system's default font. Match its
        // selection field and list rows to the current dialog font at the window DPI.
        int height = (int)((18 * GetDpiForWindow(combo) + 48) / 96);
        SendMessageW(combo, 0x153, nuint.MaxValue, height); // CB_SETITEMHEIGHT, selection field
        SendMessageW(combo, 0x153, 0, height); // List items
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DialogRect { public int Left, Top, Right, Bottom; }

    [DllImport("user32", SetLastError = true)]
    private static extern bool MapDialogRect(nint dialog, ref DialogRect rect);
    [DllImport("user32", CharSet = CharSet.Unicode, ExactSpelling = true, SetLastError = true)]
    private static extern nint CreateWindowExW(uint extended, string className, string title, uint style,
        int x, int y, int width, int height, nint parent, nint id, nint module, nint data);
    [DllImport("user32", SetLastError = true)]
    private static extern bool SetWindowPos(nint item, nint after, int x, int y, int width, int height, uint flags);
    [DllImport("user32")] private static extern bool DestroyWindow(nint item);

    private static ReadOnlySpan<int> PageControls(int page) => page switch
    {
        GeneralPage => [GeneralHeadingId, 104, AppearanceButtonId, WidgetsButtonId, PortableModeId, DataDirectoryLabelId, DataDirectoryId, OpenDataDirectoryId, DesktopDoubleClickId, DoubleClickWidgetsId,
            DesktopMenuSettingId, ConflictDetectionSettingId, BackupLabelId, ExportLayoutBackupId, ImportLayoutBackupId, LayoutBackupStatusId, RestoreNativeDesktopId],
        AppearancePage => [AppearanceThemeId, ThemeModeId, MaterialLabelId, MaterialId, AppearanceIconSizeId, IconSizeId, 240, 241,
            SliderId, 244, PaletteId, RestoreAppearanceId, 247, CornerRadiusId, 249, DelayId, 251, EdgeDistanceId, 253, TextSizeId, 255, FontFamilyId],
        AboutPage => [AboutVersionId, AboutStorageId],
        RulesPage => [RuleAutomaticId, RuleExclusionLabelId, RuleExclusionId, RuleListLabelId, RuleListId, AddRuleId,
            EditRuleId, DeleteRuleId, MoveRuleUpId, MoveRuleDownId, RulesStateId],
        WidgetsPage => [101, 102, TodoFoldId, ReminderSoundId, NoteDefaultColorLabelId, NoteDefaultColorId, NoteDefaultSizeLabelId,
            NoteDefaultSizeId, 200, SyncFolderId, PickFolderId, SynchronizeId, SyncStatusId],
        SearchPage => [105, 106, NoteHotkeyLabelId, NoteHotkeyFieldId, VisibilityHotkeyLabelId, VisibilityHotkeyFieldId, 109, 107, 108, RebuildId, RebuildStatusId],
        _ => []
    };

    private const int ThemeModeId = 242;
    private static readonly string[] ThemeModes = ["system", "light", "dark", "desktop"];
    private const int MaterialLabelId = 257, MaterialId = 258;
    private static readonly string[] Materials = ["solid", "acrylic"];
    private int originalMaterial;
    private const int IconSizeId = 243;
    private static readonly int[] IconSizes = [24, 32, 48, 64];
    private const int PaletteId = 245;
    private const int RestoreAppearanceId = 259;

    private const int CornerRadiusId = 248;
    private const int DelayId = 250;
    private static readonly int[] CollapseDelays = [250, 500, 1000];
    private const int EdgeDistanceId = 252;
    private static readonly int[] EdgeDistances = [1, 4, 8];
    private int originalEdgeDistance;
    private const int TextSizeId = 254;
    private static readonly int[] TextSizes = [12, 14, 16];
    private const int FontFamilyId = 256;
    private static readonly string[] FontFamilies = ["default", "Microsoft YaHei UI", "Consolas"];
    private int originalFontIndex;
    private int originalTextSize;
    private int originalDelay;
    private int? originalRadius;
    private int originalPalette;
    private int originalIconSize;
    private int originalMode;
    private string? originalOpacityText;

    private unsafe void SaveAppearance(nint hwnd)
    {
        if (originalOpacityText is null) return;
        nint field = GetDlgItem(hwnd, 241);
        var buffer = new char[GetWindowTextLengthW(field) + 1];
        string text;
        fixed (char* chars = buffer)
            text = new string(chars, 0, GetWindowTextW(field, chars, buffer.Length)).Trim();
        int mode = (int)SendMessageW(GetDlgItem(hwnd, ThemeModeId), 0x147, 0, 0); // CB_GETCURSEL
        if ((uint)mode >= ThemeModes.Length) throw new InvalidDataException("请选择格子主题。");
        int material = (int)SendMessageW(GetDlgItem(hwnd, MaterialId), 0x147, 0, 0);
        if ((uint)material >= Materials.Length) throw new InvalidDataException("请选择格子材质。");
        int iconIndex = (int)SendMessageW(GetDlgItem(hwnd, IconSizeId), 0x147, 0, 0);
        if ((uint)iconIndex >= IconSizes.Length) throw new InvalidDataException("请选择图标大小。");
        int iconSize = IconSizes[iconIndex];
        int palette = (int)SendMessageW(GetDlgItem(hwnd, PaletteId), 0x147, 0, 0);
        if ((uint)palette >= FenceMenu.Palettes.Length) throw new InvalidDataException("请选择格子配色。");
        nint radiusField = GetDlgItem(hwnd, CornerRadiusId);
        char* radiusText = stackalloc char[12];
        int radiusLength = GetWindowTextLengthW(radiusField);
        int? radius = null;
        if (radiusLength != 0)
        {
            if (radiusLength > 10 || !int.TryParse(new ReadOnlySpan<char>(radiusText, GetWindowTextW(radiusField, radiusText, 12)),
                System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int customRadius))
                throw new InvalidDataException("外框圆角应为非负整数。");
            radius = customRadius;
        }
        int delayIndex = (int)SendMessageW(GetDlgItem(hwnd, DelayId), 0x147, 0, 0);
        if ((uint)delayIndex >= CollapseDelays.Length) throw new InvalidDataException("请选择自动折叠延迟。");
        int delay = CollapseDelays[delayIndex];
        int edgeIndex = (int)SendMessageW(GetDlgItem(hwnd, EdgeDistanceId), 0x147, 0, 0);
        if ((uint)edgeIndex >= EdgeDistances.Length) throw new InvalidDataException("请选择贴边触发距离。");
        int edge = EdgeDistances[edgeIndex];
        int sizeIndex = (int)SendMessageW(GetDlgItem(hwnd, TextSizeId), 0x147, 0, 0);
        if ((uint)sizeIndex >= TextSizes.Length) throw new InvalidDataException("请选择格子字号。");
        int textSize = TextSizes[sizeIndex];
        int fontIndex = (int)SendMessageW(GetDlgItem(hwnd, FontFamilyId), 0x147, 0, 0);
        if ((uint)fontIndex >= FontFamilies.Length) throw new InvalidDataException("请选择格子字体。");
        if (material == originalMaterial && fontIndex == originalFontIndex && textSize == originalTextSize &&
            edge == originalEdgeDistance && delay == originalDelay && radius == originalRadius && text == originalOpacityText &&
            mode == originalMode && iconSize == originalIconSize && palette == originalPalette) return;
        double? value = null;
        if (text.Length != 0)
        {
            if (!decimal.TryParse(text, System.Globalization.NumberStyles.AllowDecimalPoint,
                System.Globalization.CultureInfo.CurrentCulture, out decimal percent) || percent is < 0 or > 100)
                throw new InvalidDataException("全局不透明度应为 0 至 100 之间的百分数。");
            value = (double)(percent / 100m);
        }
        var next = LayoutStore.Load(directory);
        if (text != originalOpacityText) next.SetGlobalOpacity(value);
        if (mode != originalMode) next.SetThemeMode(ThemeModes[mode]);
        if (material != originalMaterial) next.SetMaterial(Materials[material]);
        if (iconSize != originalIconSize) next.SetGlobalIconSize(iconSize);
        if (palette != originalPalette) next.SetGlobalPalette(FenceMenu.Palettes[palette].Key);
        if (radius != originalRadius) next.SetCornerRadius(radius);
        if (fontIndex != originalFontIndex) next.SetFontFamily(FontFamilies[fontIndex]);
        if (textSize != originalTextSize) next.SetTextSize(textSize);
        if (edge != originalEdgeDistance) next.SetEdgeDistance(edge);
        if (delay != originalDelay) next.SetGlobalCollapseDelay(delay);
        next.Save();
        applyAppearance?.Invoke(next);
        originalOpacityText = text;
        originalMode = mode;
        originalMaterial = material;
        originalIconSize = iconSize;
        originalPalette = palette;
        originalRadius = radius;
        originalFontIndex = fontIndex;
        originalTextSize = textSize;
        originalEdgeDistance = edge;
        originalDelay = delay;
    }

    private void RestoreAppearance(nint hwnd)
    {
        SendMessageW(GetDlgItem(hwnd, ThemeModeId), 0x14e, 3, 0);
        SendMessageW(GetDlgItem(hwnd, PaletteId), 0x14e, 0, 0);
        SendMessageW(GetDlgItem(hwnd, MaterialId), 0x14e, 0, 0);
        SendMessageW(GetDlgItem(hwnd, IconSizeId), 0x14e, 1, 0);
        SendMessageW(GetDlgItem(hwnd, TextSizeId), 0x14e, 0, 0);
        SendMessageW(GetDlgItem(hwnd, FontFamilyId), 0x14e, 0, 0);
        SetWindowTextW(GetDlgItem(hwnd, CornerRadiusId), "");
        SetWindowTextW(GetDlgItem(hwnd, 241), "");
        SyncOpacitySlider(hwnd);
    }

    private void ShowAppearanceStatus(nint hwnd)
    {
        nint themeStatus = GetDlgItem(hwnd, AppearanceThemeId);
        try
        {
            LayoutStore layout = LayoutStore.Load(directory);
            LayoutTheme theme = layout.Theme;
            if (originalOpacityText is null)
            {
                nint combo = GetDlgItem(hwnd, ThemeModeId);
                foreach (string name in new[] { "跟随系统", "浅色", "深色", "桌面风格" })
                    SendListText(combo, 0x143, 0, name); // CB_ADDSTRING
                originalMode = Array.FindIndex(ThemeModes, mode => string.Equals(mode, theme.Mode ?? "desktop", StringComparison.OrdinalIgnoreCase));
                if (originalMode < 0) originalMode = 3;
                SendMessageW(combo, 0x14e, (nuint)originalMode, 0); // CB_SETCURSEL
                nint materials = GetDlgItem(hwnd, MaterialId);
                SendListText(materials, 0x143, 0, "半透明纯色");
                SendListText(materials, 0x143, 0, "毛玻璃亚克力");
                originalMaterial = theme.Material == "acrylic" ? 1 : 0;
                SendMessageW(materials, 0x14e, (nuint)originalMaterial, 0);
                nint sizes = GetDlgItem(hwnd, IconSizeId);
                foreach (int size in IconSizes)
                    SendListText(sizes, 0x143, 0, $"{size} DIP");
                originalIconSize = theme.IconSize ?? 32;
                SendMessageW(sizes, 0x14e, (nuint)Array.IndexOf(IconSizes, originalIconSize), 0);
                nint presets = GetDlgItem(hwnd, PaletteId);
                foreach (var preset in FenceMenu.Palettes) SendListText(presets, 0x143, 0, preset.Name);
                originalPalette = Math.Max(0, Array.FindIndex(FenceMenu.Palettes, preset => string.Equals(preset.Key, theme.Preset, StringComparison.OrdinalIgnoreCase)));
                SendMessageW(presets, 0x14e, (nuint)originalPalette, 0);
                nint families = GetDlgItem(hwnd, FontFamilyId);
                foreach (string label in new[] { "设计默认", "微软雅黑", "等宽（Consolas）" }) SendListText(families, 0x143, 0, label);
                originalFontIndex = Array.IndexOf(FontFamilies, theme.FontFamily ?? "default");
                SendMessageW(families, 0x14e, (nuint)originalFontIndex, 0);
                nint textSizes = GetDlgItem(hwnd, TextSizeId);
                foreach (int size in TextSizes) SendListText(textSizes, 0x143, 0, $"{size} DIP");
                originalTextSize = theme.TextSize ?? 12;
                SendMessageW(textSizes, 0x14e, (nuint)Array.IndexOf(TextSizes, originalTextSize), 0);
                nint distances = GetDlgItem(hwnd, EdgeDistanceId);
                foreach (int distance in EdgeDistances) SendListText(distances, 0x143, 0, $"{distance} DIP");
                originalEdgeDistance = layout.EdgeDistance;
                SendMessageW(distances, 0x14e, (nuint)Array.IndexOf(EdgeDistances, originalEdgeDistance), 0);
                nint delays = GetDlgItem(hwnd, DelayId);
                foreach (int delay in CollapseDelays) SendListText(delays, 0x143, 0, $"{delay} ms");
                originalDelay = layout.GlobalCollapseDelay;
                SendMessageW(delays, 0x14e, (nuint)Array.IndexOf(CollapseDelays, originalDelay), 0);
                originalRadius = theme.CornerRadius;
                SetWindowTextW(GetDlgItem(hwnd, CornerRadiusId), originalRadius?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "");
                originalOpacityText = theme.Opacity is double alpha ? (alpha * 100).ToString("0.##", System.Globalization.CultureInfo.CurrentCulture) : "";
                SetWindowTextW(GetDlgItem(hwnd, 241), originalOpacityText);
                SyncOpacitySlider(hwnd);
            }
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            SetWindowTextW(themeStatus, "无法读取格子外观设置。");
        }
    }

    [DllImport("user32")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint window, uint message, nuint wParam, nint lParam);
    [DllImport("user32", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint SendListText(nint window, uint message, nuint wParam, string text);
}
