# space-rule-editor-footer Specification

## Purpose

在新建和编辑分类规则时，目录属性下拉框的底边紧贴确定与取消按钮，操作分组难以辨认。需要保持字段顺序和现有控件高度并为底部留白。

## Requirements

### Requirement: 分隔规则编辑器的目录选项与操作按钮
DeskKit SHALL 沿用原生对话框的组间留白，将确定和取消按钮整体下移，维持两侧对齐与完整的底部边距。

#### Scenario: 分隔规则编辑器的目录选项与操作按钮
- **WHEN** 用户打开新建或编辑规则
- **THEN** 目录属性与按钮之间有空白，按钮底边留在客户区内
