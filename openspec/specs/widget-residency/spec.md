# widget-residency Specification

## Purpose

在不改变真实桌面图标状态的便携测试中，逐项采集正常宿主的轻办公开关和独立搜索预览的前后工作集，以便复核资源释放与全功能内存差距。

## Requirements

### Requirement: 按窗口生命周期记录驻留
DeskKit SHALL 提供隔离的正常宿主测量，记录窗口打开及关闭后静置工作集，并明确布局、守护、搜索数据源和采样等待时长。

#### Scenario: 用户打开后关闭月历
- **WHEN** 宿主关闭月历并继续运行
- **THEN** 测量脚本保留初始、打开和关闭后静置的工作集字节数。

### Requirement: 可见轻办公窗口的静置绘制资源

便签、待办与月历 SHALL 在静置时释放自身可重建的绘图资源，并在后续绘制恢复时保留原可见结果与交互。

#### Scenario: 静置后重绘

- **WHEN** 原生窗口静置之后执行新的绘制或交互
- **THEN** 保留原显示和交互状态，并重建对应的 Direct2D 或 DirectWrite 资源

### Requirement: 小尺寸便签正文绘制驻留

Markdown 便签 SHALL 保留 DirectWrite 正文排版、颜色和滚动交互。正文绘制目标 SHALL 可用相同的原生窗口口径验证驻留和重绘。

#### Scenario: 正文静置后恢复绘制

- **WHEN** 用户查看、滚动或重新打开 Markdown 正文
- **THEN** 原生窗口展示同一内容与排版，保持其颜色、透明度与交互
