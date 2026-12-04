# desktop-mount Specification

## Purpose

为 DeskKit 提供可验证的透明桌面底板，根据 Explorer 实际图标视图和父窗口关系选择挂载位置，确保未知层级下保留用户原生桌面。

## Requirements

### Requirement: 探测并挂载桌面宿主
DeskKit SHALL 从 Explorer 实际窗口树确定唯一图标父层，在该层建立透明宿主。
#### Scenario: 可识别的布局
- **WHEN** 用户启动且具有唯一可验证的桌面层
- **THEN** 自有底板位于图标视图之下且可通过消息泵正常销毁
#### Scenario: 未知桌面层
- **WHEN** 无法核实 Explorer 图标父层
- **THEN** 宿主报告失败并保留原生图标状态
