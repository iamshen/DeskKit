# 统一桌面待办面板样式

提案名称（英文）：`2026-12-22-unify-todo-panel`

创建日期：2026-12-22

## Why

截图一中筛选框、凸起按钮、输入框和带整圈边框的清单像几套不同控件，清单标题与操作也未对齐。

## What Changes

统一标题、筛选、新建和清单的文字与交互状态，去掉清单常驻外框和按钮立体边。保留必要标签、下拉提示及输入边界。

## Capabilities

变更 [desktop-todo-panel](../../specs/desktop-todo-panel/spec.md)，新增桌面展示约束。

## Impact

涉及 TodoPanel.cs、TodoPanel.Desktop.cs、TodoRowRenderer.cs。从正常桌面组件入口验收，不改变数据格式或其他组件。
