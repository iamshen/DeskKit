# 优先使用本机 Everything IPC 检索文件

提案名称（英文）：`2026-12-04-query-everything-ipc`

创建日期：2026-12-04

## Why

交付 PRD §3.3 的文件查询策略：使用用户已经运行的 Everything 查询可用索引，并在第三方服务不可用时沿用桌匣内置文件搜索。

## What Changes

接入 Everything Unicode 本地窗口 IPC、短超时及可选开关。该提供者只替换文件查询来源，其他快捷搜索分组继续原有流程。

## Capabilities

新增 `everything-file-search`。

## Impact

涉及 Search IPC 与 App 搜索文件源。便携发布无需安装、启动和重新配置 Everything。
