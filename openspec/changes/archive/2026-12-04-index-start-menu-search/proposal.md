# 从快捷搜索打开已安装应用的快捷方式

提案名称（英文）：`2026-12-04-index-start-menu-search`

创建日期：2026-12-04

## Why

交付 PRD §3.3 应用分组，让用户通过 Alt+X 搜索 Windows 开始菜单中的程序快捷方式。

## What Changes

索引用户与公用开始菜单程序目录中的快捷方式，使用已有搜索窗口和系统默认 Shell 操作打开。

## Capabilities

新增 `application-shortcut-search`，复用本地文件切片中的路径动作。

## Impact

涉及 Search 目录来源与 App 结果分组。Windows 最近文件与 Everything 查询分别实施。
