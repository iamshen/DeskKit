# note-markdown-editing Specification

## Purpose

桌面便签用户可在原生正文编辑控件选择文本并插入 Markdown 行内标记。格式操作应支持撤销，保留光标与选区，并沿用普通正文的持久化方式。

## Requirements

### Requirement: 便签行内格式操作
便签 SHALL 提供 Markdown 加粗、斜体和删除线编辑命令。

#### Scenario: 格式化选区
- **WHEN** 用户选择文字并应用格式
- **THEN** 选区添加相应的 Markdown 标记，正文可撤销并持久保存。
