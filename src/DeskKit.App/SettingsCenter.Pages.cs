using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const ushort RestoreNativeDesktopId = 149;
    private const ushort NoteHotkeyLabelId = 151, NoteHotkeyFieldId = 152;
    private const ushort VisibilityHotkeyLabelId = 153, VisibilityHotkeyFieldId = 154;
    private const int NavigationId = 112, NavigationLabelId = 113, PageTitleId = 114, DividerId = 115;
    private const int AppearanceThemeId = 116, AppearanceIconSizeId = 117, RulesStateId = 118;
    private const nuint PageSelectionChanged = (1u << 16) | NavigationId; // LBN_SELCHANGE
    private static readonly string[] PageNames = ["常规设置", "外观与格子", "整理规则", "轻办公组件", "快捷键与搜索"];
    private int selectedPage = -1;

    private NativeDialogTemplate BuildPages()
    {
        InitializeSliderClass();
        bool hasSearch = tray?.HasSearch == true;
        bool canRebuild = hasSearch && search is not null;
        bool noteHotkey = tray?.CanConfigureNoteHotkey == true;
        bool visibilityHotkey = tray?.CanConfigureVisibilityHotkey == true;
        int count = 62 + (hasSearch ? 5 : 0) + (canRebuild ? 2 : 0);
        if (tray?.HasDesktopMenu == true)
            count++;
        if (tray?.HasDesktopHost == true)
            count++;
        if (noteHotkey)
            count += 2;
        if (visibilityHotkey)
            count += 2;
        var template = new NativeDialogTemplate("设置中心", 350, 242, (ushort)count);
        const uint child = 0x40000000, visible = 0x10000000, tab = 0x10000;
        template.Item(8, 9, 98, 12, NavigationLabelId, 0x82, "设置类别", child | visible);
        template.Item(8, 23, 98, 185, NavigationId, 0x83, "", child | visible | tab | 1, 0x200);
        template.Item(111, 9, 1, 199, DividerId, 0x82, "", child | visible | 0x11); // SS_ETCHEDVERT
        template.Item(122, 9, 218, 13, PageTitleId, 0x82, "", child | visible);

        template.Item(122, 29, 218, 16, 104, 0x80, "登录 Windows 时启动桌匣", child | tab | 3);
        template.Item(122, 49, 90, 13, DataDirectoryLabelId, 0x82, "数据目录", child);
        template.Item(224, 49, 116, 13, PortableModeId, 0x82,
            portableMode switch { true => "便携模式已启用", false => "便携模式已关闭", _ => "" }, child | 2);
        template.Item(122, 63, 151, 15, DataDirectoryId, 0x81, directory, child | tab | 0x880, 0x200);
        template.Item(279, 62, 61, 17, OpenDataDirectoryId, 0x80, "打开目录", child | tab);
        template.Item(122, 82, 218, 16, DesktopDoubleClickId, 0x80, "双击桌面空白处切换图标显示", child | tab | 3);
        template.Item(133, 100, 207, 16, DoubleClickWidgetsId, 0x80, "同时隐藏便签、待办和月历", child | tab | 3);
        if (tray?.HasDesktopMenu == true)
            template.Item(122, 120, 115, 16, DesktopMenuSettingId, 0x80, "桌面右键菜单集成", child | tab | 3);
        template.Item(239, 120, 101, 16, ConflictDetectionSettingId, 0x80, "启动时检测软件冲突", child | tab | 3);
        template.Item(122, 145, 104, 17, ExportLayoutBackupId, 0x80, "导出布局与规则备份…", child | tab);
        template.Item(236, 145, 104, 17, ImportLayoutBackupId, 0x80, "导入布局与规则备份…", child | tab);
        if (tray?.HasDesktopHost == true)
            template.Item(122, 168, 104, 17, RestoreNativeDesktopId, 0x80, "退出并恢复原生桌面", child | tab);
        template.Item(236, 171, 104, 13, LayoutBackupStatusId, 0x82, "", child);
        template.Item(122, 34, 62, 14, AppearanceThemeId, 0x82, "格子主题", child);
        template.Item(186, 31, 62, 68, ThemeModeId, 0x85, "", child | tab | 0x200003);
        template.Item(255, 34, 27, 14, MaterialLabelId, 0x82, "材质", child);
        template.Item(282, 31, 58, 60, MaterialId, 0x85, "", child | tab | 0x200003);
        template.Item(122, 55, 62, 14, AppearanceIconSizeId, 0x82, "全局图标大小", child);
        template.Item(186, 52, 125, 85, IconSizeId, 0x85, "", child | tab | 0x200003);
        template.Item(122, 77, 218, 12, 240, 0x82, "全局不透明度（0–100%，留空使用主题默认值）", child);
        template.Item(122, 93, 65, 15, 241, 0x81, "", child | tab | 0x80, 0x200);
        template.Item(190, 91, 150, 19, SliderId, 0, "全局不透明度", child | tab | 0x10, className: "msctls_trackbar32");
        template.Item(122, 119, 62, 14, 244, 0x82, "默认格子配色", child);
        template.Item(186, 116, 125, 100, PaletteId, 0x85, "", child | tab | 0x200003);
        template.Item(122, 142, 65, 14, 247, 0x82, "外框圆角（DIP）", child);
        template.Item(192, 139, 34, 15, CornerRadiusId, 0x81, "", child | tab | 0x2080, 0x200);
        template.Item(232, 142, 62, 14, 251, 0x82, "贴边触发距离", child);
        template.Item(294, 139, 46, 64, EdgeDistanceId, 0x85, "", child | tab | 0x200003);
        template.Item(122, 184, 42, 14, 253, 0x82, "格子字号", child);
        template.Item(165, 181, 48, 64, TextSizeId, 0x85, "", child | tab | 0x200003);
        template.Item(218, 184, 42, 14, 255, 0x82, "格子字体", child);
        template.Item(261, 181, 79, 64, FontFamilyId, 0x85, "", child | tab | 0x200003);
        template.Item(122, 162, 68, 12, 249, 0x82, "自动折叠延迟", child);
        template.Item(192, 158, 100, 65, DelayId, 0x85, "", child | tab | 0x200003);
        template.Item(122, 31, 218, 16, RuleAutomaticId, 0x80, "新文件自动归类", child | tab | 3);
        template.Item(122, 51, 218, 12, RuleExclusionLabelId, 0x82, "排除文件名（通配符，每行一个）", child);
        template.Item(122, 64, 218, 28, RuleExclusionId, 0x81, "", child | tab | 0x002010c4, 0x200);
        template.Item(122, 96, 218, 12, RuleListLabelId, 0x82, "自定义规则（从上到下优先匹配）", child);
        template.Item(122, 109, 218, 40, RuleListId, 0x83, "", child | tab | 0x00200001, 0x200);
        template.Item(122, 151, 42, 16, AddRuleId, 0x80, "新增…", child | tab);
        template.Item(166, 151, 42, 16, EditRuleId, 0x80, "编辑…", child | tab);
        template.Item(210, 151, 42, 16, DeleteRuleId, 0x80, "删除", child | tab);
        template.Item(254, 151, 42, 16, MoveRuleUpId, 0x80, "上移", child | tab);
        template.Item(298, 151, 42, 16, MoveRuleDownId, 0x80, "下移", child | tab);
        template.Item(236, 34, 104, 12, RulesStateId, 0x82, "", child);

        template.Item(122, 35, 218, 16, 101, 0x80, "显示农历与节气", child | tab | 3);
        template.Item(122, 54, 218, 16, 102, 0x80, "显示节假日和调休上班标记", child | tab | 3);
        template.Item(122, 73, 110, 16, TodoFoldId, 0x80, "自动折叠已完成待办", child | tab | 3);
        template.Item(239, 73, 101, 16, ReminderSoundId, 0x80, "提醒提示音", child | tab | 3);
        template.Item(122, 96, 105, 12, NoteDefaultColorLabelId, 0x82, "默认便签配色", child);
        template.Item(122, 110, 106, 105, NoteDefaultColorId, 0x85, "", child | tab | 0x200003);
        template.Item(239, 96, 101, 12, NoteDefaultSizeLabelId, 0x82, "默认便签字号", child);
        template.Item(239, 110, 101, 105, NoteDefaultSizeId, 0x85, "", child | tab | 0x200003);
        template.Item(122, 135, 218, 12, 200, 0x82, "轻办公同步目录", child);
        template.Item(122, 150, 156, 15, SyncFolderId, 0x81, "", child | tab | 0x80, 0x200);
        template.Item(285, 149, 55, 17, PickFolderId, 0x80, "选择目录…", child | tab);
        template.Item(122, 172, 55, 17, SynchronizeId, 0x80, "立即同步", child | tab);
        template.Item(183, 172, 157, 32, SyncStatusId, 0x82, "", child);

        if (hasSearch)
        {
            short searchHotkeyWidth = noteHotkey ? (short)104 : (short)218;
            template.Item(122, 32, searchHotkeyWidth, 12, 105, 0x82, "快捷搜索组合键", child);
            template.Item(122, 46, searchHotkeyWidth, 15, 106, 0x81, tray!.SearchShortcut, child | tab | 0x80, 0x200);
        }
        if (noteHotkey)
        {
            short left = hasSearch ? (short)236 : (short)122;
            template.Item(left, 32, 104, 12, NoteHotkeyLabelId, 0x82, "新建便签（留空停用）", child);
            template.Item(left, 46, 104, 15, NoteHotkeyFieldId, 0x81, tray!.NewNoteShortcut, child | tab | 0x80, 0x200);
        }
        if (visibilityHotkey)
        {
            short row = hasSearch || noteHotkey ? (short)67 : (short)32;
            template.Item(122, row, 218, 12, VisibilityHotkeyLabelId, 0x82, "桌面图标显隐（留空停用）", child);
            template.Item(122, (short)(row + 14), 104, 15, VisibilityHotkeyFieldId, 0x81, tray!.VisibilityShortcut, child | tab | 0x80, 0x200);
        }
        if (hasSearch)
        {
            int offset = visibilityHotkey ? 36 : 0;
            template.Item(122, (short)(65 + offset), 218, 16, 109, 0x80, "优先使用 Everything", child | tab | 3);
            template.Item(122, (short)(86 + offset), 218, 12, 107, 0x82, "本地索引目录（每行一个，留空关闭）", child);
            template.Item(122, (short)(100 + offset), 218, 37, 108, 0x81, string.Join(Environment.NewLine, roots), child | tab | 0x002010c4, 0x200);
            if (canRebuild)
            {
                template.Item(122, (short)(144 + offset), 87, 18, RebuildId, 0x80, "重建本地索引", child | tab);
                template.Item(215, (short)(147 + offset), 125, 16, RebuildStatusId, 0x82, "", child);
            }
        }
        template.Item(236, 215, 49, 18, 1, 0x80, "保存", child | visible | tab | 1);
        template.Item(291, 215, 49, 18, 2, 0x80, "取消", child | visible | tab);
        return template;
    }

    private void InitializeNavigation(nint hwnd)
    {
        nint navigation = GetDlgItem(hwnd, NavigationId);
        foreach (string page in PageNames)
            SendListText(navigation, 0x180, 0, page); // LB_ADDSTRING
        SendMessageW(navigation, 0x186, 0, 0); // LB_SETCURSEL
        ShowSelectedPage(hwnd);
    }

    private void ShowSelectedPage(nint hwnd)
    {
        int page = (int)SendMessageW(GetDlgItem(hwnd, NavigationId), 0x188, 0, 0); // LB_GETCURSEL
        if ((uint)page >= PageNames.Length || page == selectedPage)
            return;

        foreach (int control in PageControls(selectedPage))
            ShowWindow(GetDlgItem(hwnd, control), 0);
        selectedPage = page;
        SetWindowTextW(GetDlgItem(hwnd, PageTitleId), PageNames[page]);
        if (page == 0)
        {
            InitializeDesktopDoubleClick(hwnd);
            InitializeDesktopMenu(hwnd);
            InitializeConflictDetection(hwnd);
        }
        if (page == 1)
            ShowAppearanceStatus(hwnd);
        if (page == 2)
            ShowRulesPolicy(hwnd);
        foreach (int control in PageControls(page))
        {
            nint item = GetDlgItem(hwnd, control);
            if (item != 0)
                ShowWindow(item, 8); // Preserve keyboard focus on the navigation list.
        }
    }

    private static ReadOnlySpan<int> PageControls(int page) => page switch
    {
        0 => [104, PortableModeId, DataDirectoryLabelId, DataDirectoryId, OpenDataDirectoryId, DesktopDoubleClickId, DoubleClickWidgetsId,
            DesktopMenuSettingId, ConflictDetectionSettingId, ExportLayoutBackupId, ImportLayoutBackupId, LayoutBackupStatusId, RestoreNativeDesktopId],
        1 => [AppearanceThemeId, ThemeModeId, MaterialLabelId, MaterialId, AppearanceIconSizeId, IconSizeId, 240, 241,
            SliderId, 244, PaletteId, 247, CornerRadiusId, 249, DelayId, 251, EdgeDistanceId, 253, TextSizeId, 255, FontFamilyId],
        2 => [RuleAutomaticId, RuleExclusionLabelId, RuleExclusionId, RuleListLabelId, RuleListId, AddRuleId,
            EditRuleId, DeleteRuleId, MoveRuleUpId, MoveRuleDownId, RulesStateId],
        3 => [101, 102, TodoFoldId, ReminderSoundId, NoteDefaultColorLabelId, NoteDefaultColorId, NoteDefaultSizeLabelId,
            NoteDefaultSizeId, 200, SyncFolderId, PickFolderId, SynchronizeId, SyncStatusId],
        4 => [105, 106, NoteHotkeyLabelId, NoteHotkeyFieldId, VisibilityHotkeyLabelId, VisibilityHotkeyFieldId, 109, 107, 108, RebuildId, RebuildStatusId],
        _ => []
    };

    private const int ThemeModeId = 242;
    private static readonly string[] ThemeModes = ["system", "light", "dark"];
    private const int MaterialLabelId = 257, MaterialId = 258;
    private static readonly string[] Materials = ["solid", "acrylic"];
    private int originalMaterial;
    private const int IconSizeId = 243;
    private static readonly int[] IconSizes = [24, 32, 48, 64];
    private const int PaletteId = 245;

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
    private int originalRadius;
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
        if (radiusLength > 10 || !int.TryParse(new ReadOnlySpan<char>(radiusText, GetWindowTextW(radiusField, radiusText, 12)),
            System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out int radius))
            throw new InvalidDataException("外框圆角应为非负整数。");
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
                foreach (string name in new[] { "跟随系统", "浅色", "深色" })
                    SendListText(combo, 0x143, 0, name); // CB_ADDSTRING
                originalMode = Math.Max(0, Array.FindIndex(ThemeModes, mode => string.Equals(mode, theme.Mode, StringComparison.OrdinalIgnoreCase)));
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
                originalRadius = theme.CornerRadius ?? 8;
                SetWindowTextW(GetDlgItem(hwnd, CornerRadiusId), originalRadius.ToString(System.Globalization.CultureInfo.InvariantCulture));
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
