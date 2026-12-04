## ADDED Requirements

### Requirement: 自定义格子外框圆角
桌匣 SHALL 以 DIP 表示格子圆角，默认 8，允许方角，单格覆盖优先。

#### Scenario: 更改外观并保存
- **WHEN** 用户设置全局格子圆角
- **THEN** 继承样式的原生窗口即时重绘并在重启后保留该值。
