## ADDED Requirements

### Requirement: 便签行内格式操作
便签 SHALL 提供 Markdown 加粗、斜体和删除线编辑命令。

#### Scenario: 格式化选区
- **WHEN** 用户选择文字并应用格式
- **THEN** 选区添加相应的 Markdown 标记，正文可撤销并持久保存。
