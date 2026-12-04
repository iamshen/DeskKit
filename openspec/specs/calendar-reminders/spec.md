# calendar-reminders Specification

## Purpose

桌面宿主在用户关闭月历后继续按日程的提前量检查到点实例，通过桌面弹窗或系统托盘通知提醒用户，记录投递以避免正常重启后重复提醒。

## Requirements

### Requirement: 在宿主运行时投递日程提醒
DeskKit SHALL 在月历关闭时按实例起始时间和提前量投递所选提醒方式，对同一实例在正常重启后去重。

#### Scenario: 用户关闭月历后收到提醒
- **WHEN** 日程达到提前提醒时间且宿主运行
- **THEN** 宿主投递所选弹窗或系统通知，并记录成功投递的实例。
