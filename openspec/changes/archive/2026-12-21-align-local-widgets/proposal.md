# 本地日历、便签与待办联动

提案名称（英文）：`2026-12-21-align-local-widgets`

创建日期：2026-12-21

## Why

图 22–29 展示周、月、日程和快捷栏。图 33 的便签内容在未登录时被遮挡，桌匣需直接可编辑。

## What Changes

提供周、月、日程切换与本地新增入口，底栏连接整理、便签、搜索。便签提供新建、置顶、五色、全部便签和关闭。待办及提醒继续复用本地数据。

## Capabilities

- `align-local-widgets`：本地日历、便签与待办联动

## Impact

Widgets、App/CalendarPanel、NoteWindow、待办和本地存储。锁屏如保留仅由用户主动触发，测试不锁宿主。

参考图 22–29、33，联合验收见 2026-12-21-align-local-desktop。
