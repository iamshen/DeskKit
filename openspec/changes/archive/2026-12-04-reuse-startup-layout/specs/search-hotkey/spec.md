## ADDED Requirements

### Requirement: 从已载入布局恢复宿主快捷键
DeskKit SHALL 在初始化桌面格子与搜索快捷键时复用同一份已载入的布局。

#### Scenario: 先恢复格子再注册搜索热键
- **WHEN** 正常宿主启动且布局保存了自定义搜索组合键
- **THEN** 托盘注册此组合键，并保持不支持旧值的默认回退行为。
