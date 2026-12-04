## ADDED Requirements

### Requirement: 配置桌面显隐快捷键
DeskKit SHALL 提供可保存及停用的全局组合键，用于切换当前桌面格子可见性。

#### Scenario: 切换当前格子
- **WHEN** 用户使用成功注册的组合键
- **THEN** 宿主执行既有的显示或隐藏格子命令，并在再次触发时恢复原有窗口

#### Scenario: 变更失败或停用
- **WHEN** 新键被占用、写入失败，或用户保存空白组合
- **THEN** 失败时保留原有的组合，停用后 Windows 释放原有组合
