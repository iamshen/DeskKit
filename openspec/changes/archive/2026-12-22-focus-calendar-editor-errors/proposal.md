# 日程编辑器定位输入错误

提案名称（英文）：`2026-12-22-focus-calendar-editor-errors`

创建日期：2026-12-22

## Why

日程保存失败时仅在固定静态栏展示错误，键盘焦点仍留在保存。时间格式错误未指明开始或结束，用户需要自己寻找对应字段。

## What Changes

按表单顺序定位首个错误，标出字段含义并将焦点移到对应原生输入或选择控件。保留已输入草稿，修正后使用现有保存路径。

## Capabilities

扩充 [calendar-event-editor](../../../specs/calendar-event-editor/spec.md) 的输入错误恢复场景。

## Impact

CalendarPanel.Editor.cs、日历键盘交互回归夹具；不改变数据库或编辑器表单布局。
