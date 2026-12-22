# align-note-size-units Specification

## Purpose

便签原生菜单和轻办公设置以 px 标注字号，却按每屏 DPI 换算，外观页的格子字号使用 DIP。两个入口的单位差异容易让用户误判缩放行为。

## Requirements

### Requirement: 统一便签字号单位
DeskKit SHALL 便签字号在设置中心和单张便签菜单统一显示 DIP，沿用原字号范围、存储值和缩放计算。

#### Scenario: 统一便签字号单位
- **WHEN** 用户设置新便签默认字号并调整独立便签
- **THEN** 两个入口采用相同单位，保存、重开与独立调整保持有效
