## ADDED Requirements

### Requirement: 桌面菜单新建便签
DeskKit SHALL 在已启用的桌面空白右键级联菜单提供“新建桌面便签”，并用宿主现有的原生便签入口创建与打开一张便签。

#### Scenario: 已启用菜单升级
- **WHEN** 新版在同一路径启动且该路径的 DeskKit 桌面菜单此前已启用
- **THEN** 菜单包含“新建桌面便签”，并保持原启用状态
