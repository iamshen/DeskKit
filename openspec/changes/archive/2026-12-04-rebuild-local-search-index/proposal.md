# 从设置中心手动重建本地索引

提案名称（英文）：`2026-12-04-rebuild-local-search-index`

创建日期：2026-12-04

## Why

完成 PRD §3.5 的本地索引手动重建入口。当缓存过时或损坏时，用户可从已保存的目录重新生成内置 SQLite FTS5 文件索引。

## What Changes

在设置中心提供重建按钮和进度状态。后台构建完整索引，成功后替换旧缓存。

## Capabilities

新增 `manual-file-index-rebuild`。

## Impact

涉及设置中心、搜索会话和内置文件索引缓存。操作只写可重建缓存。
