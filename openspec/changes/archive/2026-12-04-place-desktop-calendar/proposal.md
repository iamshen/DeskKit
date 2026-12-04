## Why

月历需要与便签和待办一致支持桌面嵌入、置顶与固定显示器，使用户可保留日历在常用屏幕，同时保持独立的窗口选择。

## What Changes

- 原生月历复用待办窗口的层级与选屏模块。
- 月历层级、显示器和位置可独立保存。
- 父案 [M4 轻办公套件](../2026-12-04-deliver-widget-suite/tasks.md)。

## Capabilities

### Modified Capabilities

- `desktop-calendar`：月历窗口的层级和显示器归属。

## Impact

- App 月历及实际宿主冒烟；不改日期、节日和日程数据模型。
