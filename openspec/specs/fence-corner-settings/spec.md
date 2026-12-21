# fence-corner-settings Specification

## Purpose

用户可以从外观页设置以 DIP 表示的格子外框圆角。原生格子更改时应保留单格覆盖，重启后按布局保存值绘制，未设置时采用设计基线半径。

## Requirements

### Requirement: 自定义格子外框圆角
桌匣 SHALL 以 DIP 表示格子圆角，桌面风格默认 0，传统主题默认 8，允许恢复主题默认，单格覆盖优先。

#### Scenario: 更改外观并保存
- **WHEN** 用户设置全局格子圆角
- **THEN** 继承样式的原生窗口即时重绘并在重启后保留该值。
