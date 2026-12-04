# 在快捷搜索中索引与打开本地文件

提案名称（英文）：`2026-12-04-index-local-search-files`

创建日期：2026-12-04

## Why

为 PRD §3.3 的 Alt+X 本地文件检索提供可独立验收的入口，按名称找到文件或文件夹后交由 Windows 打开。

## What Changes

新增本地文件分组与低优先级 SQLite FTS5 可重建缓存。输入由原面板查询，支持打开、定位和复制完整路径。

## Capabilities

新增 `local-file-search`，复用 [快捷搜索](../../../specs/quick-search-panel/spec.md)。

## Impact

涉及 Search 文件索引、Shell 路径动作、App 面板及可选 `settings.json` 范围。应用、最近文档和 Everything 各有后续提案。
