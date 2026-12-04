## ADDED Requirements

### Requirement: 配置月历信息显示
DeskKit SHALL 从托盘及桌面菜单按需打开设置中心，允许用户独立选择农历和放假调休显示，保存后即时刷新并在重启后生效。

#### Scenario: 隐藏农历
- **WHEN** 用户关闭农历显示并保存
- **THEN** 当前月历移除农历文字，同时保留已启用的休班信息。
