# 对齐原生短表单

日期 2026-12-22

## Why

格子、便签、清单与显示器选择的按钮宽高和边距各异，列表实际高度受整行取整影响。

## What Changes

格子重命名、格内搜索、两类不透明度、显示器、倒数日和清单短表单必须使用 46×16 DLU 主次按钮，间隔 5 DLU，右下各留 8 DLU。

## Capabilities

### New Capabilities

- `align-compact-dialogs` 对齐原生短表单

## Impact

在 NativeDialogTemplate 共用尾行，清单保留自己的序列化器。显示器列表按指定高度布局。保留标签、键盘顺序与原生控件。
