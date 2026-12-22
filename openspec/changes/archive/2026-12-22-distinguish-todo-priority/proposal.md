# 可辨识待办优先级

提案名称（英文）：`2026-12-22-distinguish-todo-priority`

创建日期：2026-12-22

## Why

待办列表仅通过复选框描边的红、黄、灰区分优先级。用户无法仅凭形状区分高、中及普通优先级，违反 DESIGN.md 的非颜色状态提示。关联活动案 [统一桌面待办](../../2026-12-22-unify-todo-panel/proposal.md)。

## What Changes

在复选框与正文已有间隔内分别用双叹号、单叹号表示高、中优先级。保留完成勾选、删除线、优先级语义色、原生可访问名称、点击范围、正文起点和行高。

## Capabilities

修改 [desktop-todo-details](../../../specs/desktop-todo-details/spec.md) 的优先级展示要求。

## Impact

涉及 TodoRowRenderer.cs、TodoPanel.cs 的绘制回退与待办冒烟夹具。
