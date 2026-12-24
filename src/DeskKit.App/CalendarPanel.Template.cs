namespace DeskKit.App;

internal sealed unsafe partial class CalendarPanel
{
    private static byte[] BuildTemplate(bool editor = false, bool desktop = false)
    {
        const uint visibleChild = 0x50000000, tabStop = 0x10000;
        using var template = new NativeDialogTemplate(editor ? "新建日程" : "桌面月历", 252,
            (short)(editor ? 175 : CalendarCollapsedHeight), (ushort)(editor ? 17 : desktop ? 69 : 66), desktopWidget: desktop && !editor);
        if (editor)
        {
            string[] labels = ["标题", "开始（年-月-日 时:分）", "结束（年-月-日 时:分）", "提前分钟", "提醒方式", "重复", "分类"];
            for (int i = 0; i < labels.Length; i++)
            {
                short y = (short)(6 + i * 18);
                template.Item(6, y, 95, 13, (ushort)(300 + i), 0x82, labels[i], visibleChild);
                bool combo = i >= 4;
                template.Item(103, y, 142, (short)(combo ? 82 : 14), (ushort)(200 + i), (ushort)(combo ? 0x85 : 0x81),
                    "", visibleChild | tabStop | (combo ? 0x200003u : 0x80u), combo ? 0u : 0x200u);
            }
            template.Item(6, 133, 238, 13, 207, 0x82, "", visibleChild);
            template.Item(144, 151, 46, 16, 1, 0x80, "保存", visibleChild | tabStop | 1);
            template.Item(197, 151, 47, 16, 2, 0x80, "取消", visibleChild | tabStop);
            return template.Bytes();
        }
        template.Item(5, 5, 35, 15, 1, 0x80, "上个月", visibleChild | tabStop);
        template.Item(41, 7, 57, 14, 4, 0x82, "", visibleChild | 1);
        template.Item(99, 5, 35, 15, 2, 0x80, "下个月", visibleChild | tabStop);
        template.Item(135, 5, 32, 15, 3, 0x80, "今天", visibleChild | tabStop);
        template.Item(170, 7, 24, 14, 16, 0x82, "视图", visibleChild);
        template.Item(194, 5, 34, 60, ViewId, 0x85, "", visibleChild | tabStop | 3);
        template.Item(230, 5, 16, 15, DailyEggId, 0x80, "今日彩蛋", visibleChild | tabStop | 0xB);
        for (int i = 0; i < 7; i++)
            template.Item((short)(4 + i * 35), 23, 35, 12, (ushort)(20 + i), 0x82, "一二三四五六日"[i].ToString(), visibleChild | 1);
        for (int i = 0; i < 42; i++)
            template.Item((short)(4 + i % 7 * 35), (short)(37 + i / 7 * 28), 35, (short)(desktop ? 28 : 27),
                (ushort)(100 + i), 0x80, "", visibleChild | tabStop | 0xB);
        template.Item(193, 205, 52, 16, 7, 0x80, "新建日程", visibleChild | tabStop);
        template.Item(5, 209, 178, 12, 5, 0x82, "当日日程", visibleChild);
        template.Item(5, 223, 240, 39, 6, 0x83, "", visibleChild | tabStop | 0x200000 | 0x100 | (desktop ? 0u : NativeControls.ListRows));
        template.Item(5, 269, 128, 16, UpcomingToggleId, 0x80, "展开近期日程和待办", visibleChild | tabStop);
        template.Item(138, 269, 107, 16, MilestoneButtonId, 0x80, "倒数日或纪念日…", visibleChild | tabStop);
        template.Item(5, 291, 76, 16, OrganizeId, 0x80, "整理桌面", visibleChild | tabStop);
        template.Item(87, 291, 76, 16, NewNoteId, 0x80, "新建便签", visibleChild | tabStop);
        template.Item(169, 291, 76, 16, SearchId, 0x80, "快捷搜索", visibleChild | tabStop);
        template.Item(5, 313, 240, 12, UpcomingLabelId, 0x82, "未来七天的日程与待办", 0x40000000);
        template.Item(5, 327, 240, 54, UpcomingListId, 0x83, "", 0x40000000 | tabStop | 0x200000 | 0x100 | (desktop ? 0u : NativeControls.ListRows));
        if (desktop)
        {
            template.Item(5, 5, 100, 30, ClockId, 0x82, "", visibleChild);
            template.Item(200, 5, 20, 15, CalendarMenuId, 0x80, "月历菜单", visibleChild | tabStop);
            template.Item(225, 5, 20, 15, CalendarCloseId, 0x80, "关闭月历", visibleChild | tabStop);
        }
        return template.Bytes();
    }
}
