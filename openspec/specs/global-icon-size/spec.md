# global-icon-size Specification

## Purpose

用户通过原生外观设置页为全部继承全局配置的格子选择图标尺寸。该设置应立即更新真实图标的展示，并保持既有单格尺寸和其他布局字段。

## Requirements

### Requirement: 设置全局图标尺寸
桌匣 SHALL 在设置中心提供 24、32、48、64 DIP 四档全局图标大小。

#### Scenario: 调整并保存全局尺寸
- **WHEN** 用户提交新尺寸
- **THEN** 继承全局值的格子立即更新，单格覆盖继续生效，重新启动后恢复所选值。
