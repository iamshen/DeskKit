# 调整便签选区文字颜色

## Why

PRD §3.4 要求便签正文支持文字颜色。用户需要在既有 Markdown 编辑器内修改选中内容的颜色，并在便签预览确认结果。

## What Changes

- 在正文格式菜单加入文字颜色子菜单，复用便签六色主题的明暗文字色。
- 颜色以 Markdown 支持的行内 HTML 记录，可被重新修改、清除并随 Markdown 导出。
- 单独记录在 [M4 父案](../2026-12-04-deliver-widget-suite/tasks.md)。
