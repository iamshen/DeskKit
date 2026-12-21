# fence-palette-settings Specification

## Purpose

外观设置应允许使用设计规范中的七种桌面预设及六种传统配色，并可恢复为随主题选择的默认色板。修改全局配色应对继承格子即时生效并保留独立格子的颜色。

## Requirements

### Requirement: 从外观页选择预设色板
桌匣 SHALL 提供规范中的七种桌面色板、六种传统色板和随主题的默认配色。

#### Scenario: 保存一组全局配色
- **WHEN** 用户选择预设并保存
- **THEN** 已打开的格子按覆盖优先级更新，重启恢复该选择。
