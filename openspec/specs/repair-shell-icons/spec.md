# repair-shell-icons Specification

## Purpose

用户启用经典桌面菜单后可通过应用图标识别 DeskKit，升级或重启自动修复本程序缺失的图标项，保持已禁用的菜单不变。

## Requirements

### Requirement: 经典菜单图标
DeskKit SHALL 为自己的经典桌面菜单指定主程序图标，并在注册缺失图标时自动修复。

#### Scenario: 升级现有菜单
- **WHEN** 启动时发现已启用的自有菜单缺少图标
- **THEN** 注册指向当前主程序的图标，保留其他应用项
