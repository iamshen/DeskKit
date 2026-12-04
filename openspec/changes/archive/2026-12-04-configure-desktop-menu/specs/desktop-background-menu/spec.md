## ADDED Requirements

### Requirement: 从常规设置配置菜单集成
DeskKit SHALL 在常规设置显示当前桌面右键菜单开关，并通过原有 Shell 注册路径应用变更。

#### Scenario: 设置与托盘共用状态
- **WHEN** 用户保存开关或使用托盘修改集成状态
- **THEN** Windows 注册启用状态与两个入口一致，未保存的草稿不改变注册
