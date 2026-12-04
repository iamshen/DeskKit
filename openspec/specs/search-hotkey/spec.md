# search-hotkey Specification

## Purpose

允许用户从设置中心更换 Windows 全局搜索组合键并恢复保存的键位，在系统占用新组合或布局无法写入时保留仍可用的搜索入口和原有快捷键。

## Requirements

### Requirement: 配置全局搜索组合键
DeskKit SHALL 使用保存的搜索热键注册 Windows 全局快捷键，默认 Alt+X；无法注册新键或写入配置时旧键保持有效。

#### Scenario: 新键已被占用
- **WHEN** 用户保存其他程序占用的组合键
- **THEN** 设置窗口报告冲突，保留旧热键及布局中的原有配置。

### Requirement: 从已载入布局恢复宿主快捷键
DeskKit SHALL 在初始化桌面格子与搜索快捷键时复用同一份已载入的布局。

#### Scenario: 先恢复格子再注册搜索热键
- **WHEN** 正常宿主启动且布局保存了自定义搜索组合键
- **THEN** 托盘注册此组合键，并保持不支持旧值的默认回退行为。
