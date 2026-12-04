# new-note-hotkey Specification

## Purpose

允许用户在快捷键与搜索页配置用于新建桌面便签的 Windows 全局组合键，并在重启后恢复配置。可清空组合键关闭入口，发生占用或保存失败时保留原有可用绑定。

## Requirements

### Requirement: 配置新建便签全局快捷键
DeskKit SHALL 从快捷键与搜索页配置或停用用于创建桌面便签的 Windows 全局组合键，并在重启后恢复配置。

#### Scenario: 通过组合键创建便签
- **WHEN** 用户按下已配置并成功注册的组合键
- **THEN** 宿主执行现有的新建桌面便签动作

#### Scenario: 组合键不可用
- **WHEN** 用户尝试使用已被占用的组合键或保存失败
- **THEN** 设置中心报告错误，原来成功注册的组合保持可用
