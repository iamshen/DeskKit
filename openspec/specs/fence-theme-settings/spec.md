# fence-theme-settings Specification

## Purpose

用户在外观页选择格子的全局主题模式时，已显示的格子应即时使用相应色板。保留独立格子的主题优先级和布局中其他外观设置。

## Requirements

### Requirement: 选择全局格子主题
设置中心 SHALL 提供桌面风格（缺省）、浅色、深色和跟随系统四种模式并持久保存。

#### Scenario: 改变全局主题
- **WHEN** 用户保存新的模式
- **THEN** 继承主题的格子立即重绘，独立的单格主题继续生效。
