# 统一原生表单纵向滚动条

提案名称（英文）：`2026-12-22-style-scrollbars`

创建日期：2026-12-22

## Why

自有表单已统一输入框及下拉框的轮廓、颜色和交互反馈，原生纵向滚动条仍使用传统宽滑块，视觉上与其他控件不协调。

## What Changes

在自有表单的原生多行输入框、列表和展开的组合框列表上统一纵向滚动条的细滑块和端点，沿用实际系统滚动几何、命中及可访问性。在高对比模式回退系统绘制。

## Capabilities

增量规格 `style-native-scrollbars`，与现有 `style-native-fields` 及 `adopt-form-controls` 共同约束自有表单。

## Impact

共用 NativeControls 接入和绘制纵向滚动条，保持系统托管对话框及无框自绘组件的现有行为。不变更布局、数据和滚动模型。
