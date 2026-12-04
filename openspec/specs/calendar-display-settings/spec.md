# calendar-display-settings Specification

## Purpose

通过按需创建的桌面设置窗口调整月历的农历和节假日调休显示，独立保存用户选择，刷新正在使用的月历，并在宿主重启后恢复原有显示偏好。

## Requirements

### Requirement: 配置月历信息显示
DeskKit SHALL 从托盘及桌面菜单按需打开设置中心，允许用户独立选择农历和放假调休显示，保存后即时刷新并在重启后生效。

#### Scenario: 隐藏农历
- **WHEN** 用户关闭农历显示并保存
- **THEN** 当前月历移除农历文字，同时保留已启用的休班信息。
