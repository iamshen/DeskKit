# widget-residency Specification

## Purpose

在不改变真实桌面图标状态的便携测试中，逐项采集正常宿主的轻办公开关和独立搜索预览的前后工作集，以便复核资源释放与全功能内存差距。

## Requirements

### Requirement: 按窗口生命周期记录驻留
DeskKit SHALL 提供隔离的正常宿主测量，记录窗口打开及关闭后静置工作集，并明确布局、守护、搜索数据源和采样等待时长。

#### Scenario: 用户打开后关闭月历
- **WHEN** 宿主关闭月历并继续运行
- **THEN** 测量脚本保留初始、打开和关闭后静置的工作集字节数。
