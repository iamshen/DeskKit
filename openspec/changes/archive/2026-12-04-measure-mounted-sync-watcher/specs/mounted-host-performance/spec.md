## ADDED Requirements

### Requirement: 同步监听启用时的组合性能测量

测量工具 SHALL 支持使用隔离同步目录运行既有组合场景。

#### Scenario: 开启同步监听采样

- **WHEN** 使用启用同步监听的选项启动挂载宿主
- **THEN** 工具确认本轮首次同步观察后记录组合性能。
