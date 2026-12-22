## Context

合成日历拦截原生控件 WM_PAINT；PresentSurface 为日期和按钮传递 Focused，但 AddRows 只使用 LB_GETCURSEL 产生 Selected，导致列表有实际焦点时界面可能仍无焦点提示。

## Decisions

基于 PresentSurface 已读取的 GetFocus，检查列表 HWND；以 LB_GETCARETINDEX 取得原生当前焦点行，与 LB_GETCURSEL 独立传递。复用 CalendarDesktopRenderer 已有正文色 1 DIP 焦点绘制。空表或焦点行不可见时对列表整个现有区域绘制焦点框。原生控件、选中行为、滚动和名称维持。

## Risks / Trade-offs

保留 WM_SETFOCUS/KILLFOCUS 后的异步重合成。以实际线程焦点、原生列表选择和合成右缘像素，对照聚焦、选中、失焦及空表。
