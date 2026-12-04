## Context

月历由托盘按需打开。待办已具备原生窗口层级与显示器归属，月历沿用同一实现。

## Decisions

月历的选择保存到现有设置 `widgets.calendar_window`。实际常驻宿主把月历挂载到 Explorer 桌面层，置顶时升为独立工具窗；已打开的月历接收显示拓扑变更。

## Goals / Non-Goals

保留现有月历的日期选择、日程编辑、提醒和关闭释放行为。
