# 明确系统提示的层级和操作

日期 2026-12-22

## Why

解散和取消映射目前只能选是或否，升级的确认按钮也无法直接表明结果。冲突及更新失败的整段说明挤在同一行内，没有突出下一步操作。

## What Changes

系统提示必须（MUST）清楚表达主要动作及影响，取消为确认框默认选择，冲突和失败消息保留图标与恢复办法。

## Capabilities

### New Capabilities

- `clarify-native-prompts` 明确系统提示的层级和操作

## Impact

采用 Windows TaskDialogIndirect，显式指定标题、正文和操作动词。旧系统调用失败回退到原生消息框。
