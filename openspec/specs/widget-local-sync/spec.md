# widget-local-sync Specification

## Purpose

让 DeskKit 用户选择可由系统文件同步工具管理的本地目录，通过一致的版本快照在不同电脑共享轻办公数据库和便签图片，并能保留相互冲突的修改。

## Requirements

### Requirement: 用户配置轻办公同步目录
DeskKit SHALL 保存每个配置的同步目录，并能通过用户操作发布或检查已发布的轻办公快照。

#### Scenario: 新设备读取已有快照
- **WHEN** 用户选择含轻办公快照的目录，且本机无数据或仍匹配最后同步版本
- **THEN** DeskKit 校验数据库和引用图片，在安全的导入时机启用匹配的快照，并保留已有本机数据的恢复副本

#### Scenario: 两端均有修改
- **WHEN** 本机与共享目录均已修改或共享目录有多个版本头
- **THEN** 原有数据及文件保留，DeskKit 提示版本冲突，不自动替换任一端记录
