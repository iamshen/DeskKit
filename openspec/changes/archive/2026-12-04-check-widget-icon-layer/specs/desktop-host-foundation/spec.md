## ADDED Requirements

### Requirement: 组件挂载层级验收读取原生列表状态
桌匣的层级验收 SHALL 同时核对 Explorer 原生图标列表自身的可见样式与轻办公组件相对 DefView 的兄弟顺序。

#### Scenario: 原生图标隐藏
- **WHEN** 便签、待办或月历嵌入桌面且原生列表隐藏
- **THEN** 验收检查组件位于 DefView 之上，列表可见时检查组件位于 DefView 之下。
