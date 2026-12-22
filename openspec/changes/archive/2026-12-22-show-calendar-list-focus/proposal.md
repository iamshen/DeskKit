# 日历日程列表键盘焦点

提案名称（英文）：`2026-12-22-show-calendar-list-focus`

创建日期：2026-12-22

## Why

透明桌面日历的当日和近期列表使用原生 HWND 接受 Tab 焦点，但合成层绘制仅传递选中状态，丢失独立的焦点轮廓。关联 [今日双色圆环](../2026-12-22-distinguish-calendar-today/proposal.md)。

## What Changes

焦点位于日程列表时，按原生列表的 caret 行绘制现有正文色焦点框，保留选中高亮。空列表或 caret 不可见时在列表区域画同一焦点框。

## Capabilities

扩充 [desktop-calendar](../../../specs/desktop-calendar/spec.md) 的列表键盘焦点要求。

## Impact

CalendarPanel.Desktop.cs、日历键盘交互回归夹具。
