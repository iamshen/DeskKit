# 核对月历日期按钮的无效重绘

提案名称：2026-12-04-reduce-calendar-day-redraw
创建日期：2026-12-04

## Why
月历显示伴随可测私有页增量。日期选择会发起原生绘图和文本布局，需先核对次数及共享目标生命周期，找出可避免的同月重复工作，同时保留实际日期控件和原生交互。

## What Changes
诊断正常日历按钮的绘制次数、触达单元、真实文本布局和目标复用。仅在可重复改善时减少不变日期的重绘。

## Capabilities
- widget-residency

## Impact
关联 [实际安装四窗归因](../2026-12-04-attribute-installed-window-pages/delivery.md)。
