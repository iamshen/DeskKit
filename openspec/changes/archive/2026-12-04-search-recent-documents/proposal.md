# 在快捷搜索中显示最近使用的文档

提案名称（英文）：`2026-12-04-search-recent-documents`

创建日期：2026-12-04

## Why

交付 PRD §3.3 的常用文档速开，在空查询也可从最近列表重新进入已有文件。

## What Changes

将 Windows Recent 目录可用的文档目标与桌匣自身的文档打开记录合并，在快捷搜索展示最近分组。

## Capabilities

新增 `recent-document-search`。

## Impact

涉及 Shell 快捷方式解析、Search 临时索引及 App 打开记录。预览从临时 Recent 与缓存取数据。
