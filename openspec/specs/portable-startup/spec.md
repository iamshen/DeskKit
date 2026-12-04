# portable-startup Specification

## Purpose

通过隔离便携程序测量 Windows 全新进程到正常宿主窗口可响应的时间，分别记录首次启动和恢复已有便签的样本，复核宿主的底层挂载状态。

## Requirements

### Requirement: 可复核的正常启动测量
DeskKit SHALL 提供隔离便携启动探针，分别观测空数据首次启动与用户便签恢复启动，报告可响应的宿主窗口并核验管道健康。

#### Scenario: 已有便签的新进程
- **WHEN** 测试在临时目录保存便签并重新启动 DeskKit.exe
- **THEN** 应测量新进程启动到托盘可响应的时间，同时确认便签窗口恢复。
