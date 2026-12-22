# 隐藏桌面便签正文滚动条

提案名称（英文）：`2026-12-22-hide-note-scrollbar`

创建日期：2026-12-22

## Why

截图三中只有一行文字，右侧仍显示灰色轨道和上下箭头，打断了便签底色。

## What Changes

所有正文长度均隐藏右侧滚动条，保留长文阅读、选择和编辑。仅调整便签正文。

## Capabilities

变更 [desktop-note-windows](../../specs/desktop-note-windows/spec.md)，新增桌面展示约束。

## Impact

涉及 NoteWindow.cs 及其正文布局分部。从正常桌面组件入口验收，不改变数据格式或其他组件。
