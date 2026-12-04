# note-header-rendering Specification

## Purpose

便签标题栏需要随用户配色和窗口大小重绘。此规范约束纯色背景绘制的初始化范围，以减少独立桌面便签长时间打开时的工作集，同时保持编辑、缩放和恢复行为。

## Requirements

### Requirement: 便签标题栏仅初始化所需绘制资源
便签标题栏 SHALL 使用 Direct2D 绘制既有背景，且无需初始化 DirectWrite 文字格式。

#### Scenario: 新建便签
- **WHEN** 用户新建便签并显示标题栏
- **THEN** 标题栏以原颜色绘制，正文可编辑，无独立字体工厂开销。
