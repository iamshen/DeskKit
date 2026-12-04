# note-markdown-editing Specification

## Purpose

桌面便签用户可在原生正文编辑控件选择文本并插入 Markdown 行内标记。格式操作应支持撤销，保留光标与选区，并沿用普通正文的持久化方式。

## Requirements

### Requirement: 便签行内格式操作
便签 SHALL 提供 Markdown 加粗、斜体和删除线编辑命令。

#### Scenario: 格式化选区
- **WHEN** 用户选择文字并应用格式
- **THEN** 选区添加相应的 Markdown 标记，正文可撤销并持久保存。

### Requirement: 编辑便签列表与清单
便签 SHALL 支持无序、有序列表和可勾选的 Markdown 清单。

#### Scenario: 多行生成清单
- **WHEN** 用户对所选行应用清单并切换勾选
- **THEN** 每行保留正文及缩进，勾选状态随正文持久化。

### Requirement: 选区高亮与颜色保留既有强调

选区编辑 SHALL 在高亮、设置或清除选区颜色时保留已有强调和字面文本。

#### Scenario: 选区从加粗内部延伸到普通正文

- **WHEN** 用户对跨越加粗边界的正文选择高亮或颜色
- **THEN** 预览保留原加粗范围，所选文字呈现指定样式，撤销可恢复原始正文。
