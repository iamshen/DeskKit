# note-markdown-preview Specification

## Purpose

用户可以阅读便签正文的粗体、斜体、删除线、列表及清单，使用键盘滚动并返回编辑。正文仍使用原有的 Markdown 源，始终可以与原图链接一并导出。

## Requirements

### Requirement: 在便签中预览 Markdown

桌面便签 SHALL 支持从当前正文切换到 Direct2D 与 DirectWrite 绘制的预览，使用便签配色与正文字号，提供辅助技术可读的文本和长正文滚动。

#### Scenario: 查看有格式的便签后继续编辑

- **WHEN** 用户打开包含粗体、斜体、删除线、列表或勾选清单的正文预览
- **THEN** 正文按相应格式显示并可返回编辑
- **AND** 持久化及 Markdown 导出保持原源文，附件继续可打开

#### Scenario: 在预览中切换清单项

- **WHEN** 用户点击可见的复选符，或在预览中用键盘选择并切换清单项
- **THEN** 原位更新显示及该清单项的保存状态
- **AND** 保留其他正文格式和滚动，并仍可返回编辑和撤销
