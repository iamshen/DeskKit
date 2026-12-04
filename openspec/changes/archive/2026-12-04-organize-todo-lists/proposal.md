# 筛选和整理桌面待办清单

提案名称（英文）：2026-12-04-organize-todo-lists

创建日期：2026-12-04

## Why

待办面板当前只展示默认清单，其他清单仅能从命令行访问。用户需要直接在桌面切换范围，并整理现有任务和新任务。

## What Changes

- 待办面板提供全部、今日、已完成和自定义清单筛选。
- 用户可以新建清单、在当前清单内快速添加待办，并把已有任务移动到其他清单。
- 保留原 CLI 数据和 SQLite 原任务 ID；空清单也能在重启后恢复。

## Capabilities

新增 desktop-todo-lists。

更新 desktop-todo-panel 的行选择与勾选交互。

## Impact

仅影响 App 待办面板和 Widgets 待办存储。沿用现有 Shell 托盘入口。
