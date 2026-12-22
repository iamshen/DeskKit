# 调整桌面日历与当日日程间距

提案名称（英文）：`2026-12-22-align-calendar-agenda`

创建日期：2026-12-22

## Why

截图二中星期、日期、农历和日程标题挤在一起，标题与新建入口高低不一。空日程又把底部操作推得很远。

## What Changes

分开日期网格与日程标题，对齐新建入口，让空列表回收留白。覆盖周、月、日程视图，保持日程编辑器不变。

## Capabilities

变更 [desktop-calendar](../../specs/desktop-calendar/spec.md)，新增桌面展示约束。

## Impact

涉及 CalendarPanel.Desktop.cs、CalendarDesktopRenderer.cs。从正常桌面组件入口验收，不改变数据格式或其他组件。
