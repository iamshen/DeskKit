## Context

截图二中星期、日期、农历和日程标题挤在一起，标题与新建入口高低不一。空日程又把底部操作推得很远。 以 PRD §3.6 和 [设计令牌](../../specs/design-tokens.md) 为基线，按 96 DPI 设计，沿用 Direct2D / DirectWrite 与 Per-Monitor DPI V2。

## Decisions

现有 308 DIP 窗宽、两侧 14 DIP、七列各 40 DIP 保持。星期行与日期区沿用底部两排间的 4 DIP 间隔，日期区末行与标题间复用 6 DIP 分组留白。周、月视图日期行高 48 DIP，上下各留 3 DIP。日期数字采用 14 DIP 半粗体，农历沿用 12 DIP 常规字重。日期与今日环占 20 DIP，留 6 DIP 后绘制 16 DIP 农历或节气，节假日角标与日期同高。标题与新建共用 28 DIP 行和文字中线。纯日程视图从导航行下方起排。

## Risks / Trade-offs

当前 DayTop 紧贴网格末行，DayListId 固定高 120 DIP。空列表收至零并移出 Tab 顺序，标题后留 6 DIP 再排底部操作。有数据时按完整行占高，上限沿用 120 DIP，超出可滚动。共用行边界计算 FooterTop、展开区、宿主高度及命中范围，切日、增删和展开时同步刷新，保持窗口锚点并核对工作区边界。
