## ADDED Requirements

### Requirement: 从外观页调整全局格子不透明度
桌匣 SHALL 允许在设置中心将全局不透明度设为 0 至 100% 或恢复主题默认。

#### Scenario: 保存全局样式
- **WHEN** 用户调整全局不透明度
- **THEN** 继承该值的格子立即重绘，单格覆盖继续生效，重启后恢复。
