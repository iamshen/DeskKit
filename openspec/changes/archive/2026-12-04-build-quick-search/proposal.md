# 用 Alt+X 搜索桌匣便签和待办

提案名称（英文）：`2026-12-04-build-quick-search`

创建日期：2026-12-04

## Why

交付 PRD §3.3 的快捷搜索入口，使用户可从任意前台窗口检索当前桌匣数据，并进入对应便签或待办。

## What Changes

注册 Alt+X，接入托盘与桌面右键菜单。按需创建可键盘操作的搜索面板，使用 SQLite FTS5 查询便签标题、正文及默认待办清单。

## Capabilities

新增 `quick-search-panel`。

## Impact

涉及 Search、Widgets 只读快照、Host 渲染及 App 操作接线。依赖 M4 便签编辑及待办面板的真实打开入口。Everything、最近文档、文件目录、应用索引、自定义热键与设置为后续交付。
