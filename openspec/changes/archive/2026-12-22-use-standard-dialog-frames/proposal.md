# 为有标题窗口恢复标准系统框架

日期 2026-12-22

## Why

桌面和表单错误共用工具窗口属性，导致表单使用小标题栏、红色小关闭按钮，虽然图标句柄已装入也不能在标题位置正常显示。

## What Changes

有标题的应用窗口必须（MUST）使用标准系统标题栏、DeskKit 图标与系统关闭按钮。仅无框桌面组件使用原工具层级，系统管理原生圆角与阴影。

## Capabilities

### New Capabilities

- `use-standard-dialog-frames` 为有标题窗口恢复标准系统框架

### Modified Capabilities

- deskkit-app-icon 对有标题窗口核对图标的实际显示。

## Impact

按窗口用途选择扩展样式。桌面宿主、无框搜索和托盘不受影响。图标、系统关闭和窗口所有者沿用原生机制。
