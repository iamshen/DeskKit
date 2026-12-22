# 收紧静音提醒正文

日期 2026-12-22

## Why

单行提醒显示大块空输入框和灰色滚动条。

## What Changes

待办及日程静音弹窗必须按实际折行数收紧短文，保留只读复制、确定焦点和长文滚动。

## Capabilities

### New Capabilities

- `compact-quiet-reminders` 收紧静音提醒正文

## Impact

在原生只读控件排版完成后测量行数，短文隐藏竖滚动条，并保留长文原有上限。不改变声音和投递设置。
