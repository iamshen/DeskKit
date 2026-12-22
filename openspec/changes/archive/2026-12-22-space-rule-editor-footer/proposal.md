# 分隔规则编辑器的目录选项与操作按钮

提案名称（英文）：`2026-12-22-space-rule-editor-footer`

创建日期：2026-12-22

## Why

在新建和编辑分类规则时，目录属性下拉框的底边紧贴确定与取消按钮，操作分组难以辨认。需要保持字段顺序和现有控件高度并为底部留白。

## What Changes

沿用原生对话框的组间留白，将确定和取消按钮整体下移，维持两侧对齐与完整的底部边距。

## Capabilities

- space-rule-editor-footer

## Impact

SettingsCenter.RuleEditor.cs 和 rules-editor.py
