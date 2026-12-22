# 透明日历清晰标记今天

提案名称（英文）：`2026-12-22-distinguish-calendar-today`

创建日期：2026-12-22

## Why

桌面风格蓝色今日圆环与蓝色壁纸相近，肉眼难区分该圆环及独立的键盘焦点框。关联活动案 [日历日期与日程布局](../../2026-12-22-align-calendar-agenda/proposal.md)。

## What Changes

保留现有的 18 DIP 直径、1.5 DIP 蓝色圆环。使用当前桌面正文色及既有 1 DIP 边框宽度，在蓝环外侧增加高辨识度描边。

## Capabilities

新增 [desktop-calendar](../../../specs/desktop-calendar/spec.md) 的透明桌面今日标记要求。

## Impact

CalendarDesktopRenderer.cs、日历冒烟夹具、PRD §3.6、视觉令牌。传统非透明预览保持其现有系统主题圆环。
