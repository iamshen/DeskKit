using System.Runtime.InteropServices;
using DeskKit.Core.Layouts;
using DeskKit.Core.Rules;

namespace DeskKit.App;

internal sealed partial class SettingsCenter
{
    private const int NavigationId = 112, NavigationLabelId = 113, PageTitleId = 114, DividerId = 115;
    private const int AppearanceThemeId = 116, AppearanceIconSizeId = 117, RulesStateId = 118;
    private const nuint PageSelectionChanged = (1u << 16) | NavigationId; // LBN_SELCHANGE
    private static readonly string[] PageNames = ["常规设置", "外观与格子", "整理规则", "轻办公组件", "快捷键与搜索"];
    private int selectedPage = -1;

    private NativeDialogTemplate BuildPages()
    {
        bool canRebuild = tray is not null && search is not null;
        var template = new NativeDialogTemplate("设置中心", 350, 205, (ushort)(tray is null ? 18 : canRebuild ? 25 : 23));
        const uint child = 0x40000000, visible = 0x10000000, tab = 0x10000;
        template.Item(8, 9, 98, 12, NavigationLabelId, 0x82, "设置类别", child | visible);
        template.Item(8, 23, 98, 148, NavigationId, 0x83, "", child | visible | tab | 1, 0x200);
        template.Item(111, 9, 1, 162, DividerId, 0x82, "", child | visible | 0x11); // SS_ETCHEDVERT
        template.Item(122, 9, 218, 13, PageTitleId, 0x82, "", child | visible);

        template.Item(122, 35, 218, 16, 104, 0x80, "登录 Windows 时启动桌匣", child | tab | 3);
        template.Item(122, 35, 218, 14, AppearanceThemeId, 0x82, "", child);
        template.Item(122, 55, 218, 14, AppearanceIconSizeId, 0x82, "", child);
        template.Item(122, 35, 218, 14, RulesStateId, 0x82, "", child);

        template.Item(122, 35, 218, 16, 101, 0x80, "显示农历与节气", child | tab | 3);
        template.Item(122, 54, 218, 16, 102, 0x80, "显示节假日和调休上班标记", child | tab | 3);
        template.Item(122, 73, 218, 16, TodoFoldId, 0x80, "自动折叠已完成待办", child | tab | 3);
        template.Item(122, 98, 218, 12, 200, 0x82, "轻办公同步目录", child);
        template.Item(122, 113, 156, 15, SyncFolderId, 0x81, "", child | tab | 0x80, 0x200);
        template.Item(285, 112, 55, 17, PickFolderId, 0x80, "选择目录…", child | tab);
        template.Item(122, 135, 55, 17, SynchronizeId, 0x80, "立即同步", child | tab);
        template.Item(183, 135, 157, 32, SyncStatusId, 0x82, "", child);

        if (tray is not null)
        {
            template.Item(122, 32, 218, 12, 105, 0x82, "快捷搜索组合键", child);
            template.Item(122, 46, 218, 15, 106, 0x81, tray.SearchShortcut, child | tab | 0x80, 0x200);
            template.Item(122, 65, 218, 16, 109, 0x80, "优先使用 Everything", child | tab | 3);
            template.Item(122, 86, 218, 12, 107, 0x82, "本地索引目录（每行一个，留空关闭）", child);
            template.Item(122, 100, 218, 37, 108, 0x81, string.Join(Environment.NewLine, roots), child | tab | 0x002010c4, 0x200);
            if (canRebuild)
            {
                template.Item(122, 144, 87, 18, RebuildId, 0x80, "重建本地索引", child | tab);
                template.Item(215, 147, 125, 16, RebuildStatusId, 0x82, "", child);
            }
        }
        template.Item(236, 178, 49, 18, 1, 0x80, "保存", child | visible | tab | 1);
        template.Item(291, 178, 49, 18, 2, 0x80, "取消", child | visible | tab);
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
        if (page == 1)
            ShowAppearanceStatus(hwnd);
        if (page == 2)
            ShowRulesStatus(hwnd);
        foreach (int control in PageControls(page))
        {
            nint item = GetDlgItem(hwnd, control);
            if (item != 0)
                ShowWindow(item, 8); // Preserve keyboard focus on the navigation list.
        }
    }

    private static ReadOnlySpan<int> PageControls(int page) => page switch
    {
        0 => [104],
        1 => [AppearanceThemeId, AppearanceIconSizeId],
        2 => [RulesStateId],
        3 => [101, 102, TodoFoldId, 200, SyncFolderId, PickFolderId, SynchronizeId, SyncStatusId],
        4 => [105, 106, 109, 107, 108, RebuildId, RebuildStatusId],
        _ => []
    };

    private void ShowAppearanceStatus(nint hwnd)
    {
        nint themeStatus = GetDlgItem(hwnd, AppearanceThemeId);
        nint iconStatus = GetDlgItem(hwnd, AppearanceIconSizeId);
        try
        {
            LayoutTheme theme = LayoutStore.Load(directory).Theme;
            string mode = theme.Mode switch { "light" => "浅色", "dark" => "深色", _ => "跟随系统" };
            SetWindowTextW(themeStatus, $"格子主题 · {mode}");
            SetWindowTextW(iconStatus, theme.IconSize is int size ? $"全局图标大小 · {size} DIP" : "全局图标大小 · 默认");
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            SetWindowTextW(themeStatus, "无法读取格子外观设置。");
            SetWindowTextW(iconStatus, string.Empty);
        }
    }

    private void ShowRulesStatus(nint hwnd)
    {
        nint status = GetDlgItem(hwnd, RulesStateId);
        try
        {
            string path = Path.Combine(directory, "rules.json");
            using var source = File.Exists(path) ? File.OpenRead(path) : null;
            var classifier = source is null ? DesktopClassifier.Default : DesktopClassifier.Load(source);
            SetWindowTextW(status, classifier.AutoOrganizeNewFiles ? "新文件自动归类已开启。" : "新文件自动归类已关闭。");
        }
        catch (Exception error) when (IsSettingsError(error))
        {
            SetWindowTextW(status, "无法读取整理规则。");
        }
    }

    [DllImport("user32")] private static extern bool ShowWindow(nint window, int command);
    [DllImport("user32", ExactSpelling = true)] private static extern nint SendMessageW(nint window, uint message, nuint wParam, nint lParam);
    [DllImport("user32", EntryPoint = "SendMessageW", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern nint SendListText(nint window, uint message, nuint wParam, string text);
}
