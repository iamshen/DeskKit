# desktop-todo-reminders Specification

## Purpose

让 DeskKit 用户在面板关闭时收到未完成待办的到期提醒，休眠、关闭后重启时补上错过的提醒，同一个任务的同一截止时间只记录一次通知。

## Requirements

### Requirement: 后台待办到期通知
DeskKit SHALL 在未完成待办达到截止时按用户选择提交 Windows Shell 通知或显示原生弹窗，无需打开待办面板。

#### Scenario: 到期和重新启动
- **WHEN** 一个有截止时间的待办达到截止，或应用重启读到未提醒的过期任务
- **THEN** 应用提交到期提醒，在 Shell 接受或用户关闭提醒弹窗后持久化对应任务 ID 与截止时间，重启不重复提交相同提醒

#### Scenario: 改期或完成
- **WHEN** 用户更改任务截止时间、解除截止或勾选完成
- **THEN** 应用只对仍未完成且当前有截止时间的到期任务提交提醒，改期后的期限可独立提醒
