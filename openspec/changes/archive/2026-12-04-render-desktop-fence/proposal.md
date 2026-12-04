# 显示原生桌面格子

提案名称（英文）：2026-12-04-render-desktop-fence
创建日期：2026-12-04

## Why

M2 首先提供可直接看到目录文件的桌面格子。格子的窗口、排版和图标须使用系统原生 API。

## What Changes

在 DeskKit 正常入口显示带标题、Windows Shell 文件图标和文件名的原生格子；消费当前目录快照和已有布局。共享同一绘制路径的独立窗口用于隔离验收。

## Capabilities

新增 desktop-fence-rendering。

## Impact

涉及 Host 原生渲染、App 装配及 Shell 文件图标。目录读取、持久布局、文件菜单和拖拽沿用相应子案。
