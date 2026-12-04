# desktop-background-menu Specification

## Purpose

让用户从 Windows 桌面空白处调用桌匣已有动作，并保留按用户关闭这组菜单的能力。菜单动作沿用桌匣主实例的布局和退出生命周期。

## Requirements

### Requirement: 切换桌面空白菜单组

桌匣 SHALL 提供桌面空白菜单开关，并在启用时以每用户注册表方式发布已有桌匣动作。

#### Scenario: 用户启用或关闭菜单组
- **WHEN** 用户从桌匣开关启用或关闭桌面右键菜单
- **THEN** Explorer 的经典桌面菜单增加或移除 DeskKit 级联，保留其他菜单组

#### Scenario: 从桌面菜单发起动作
- **WHEN** 用户调用菜单组中的一条已注册命令
- **THEN** 同账户同登录会话的桌匣主实例接收固定动词，并在宿主 UI 线程执行对应功能

#### Scenario: 桌匣已经退出
- **WHEN** 用户调用退出桌匣
- **THEN** 命令结束，Windows 桌面图标状态继续保持

### Requirement: 桌面菜单新建便签
DeskKit SHALL 在已启用的桌面空白右键级联菜单提供“新建桌面便签”，并用宿主现有的原生便签入口创建与打开一张便签。

#### Scenario: 已启用菜单升级
- **WHEN** 新版在同一路径启动且该路径的 DeskKit 桌面菜单此前已启用
- **THEN** 菜单包含“新建桌面便签”，并保持原启用状态

### Requirement: 从常规设置配置菜单集成
DeskKit SHALL 在常规设置显示当前桌面右键菜单开关，并通过原有 Shell 注册路径应用变更。

#### Scenario: 设置与托盘共用状态
- **WHEN** 用户保存开关或使用托盘修改集成状态
- **THEN** Windows 注册启用状态与两个入口一致，未保存的草稿不改变注册

### Requirement: Explorer 展开已启用的桌面级联
DeskKit SHALL 注册 Explorer 能够展开的桌面菜单级联，并在同一路径启动时修复此前缺少级联链接的启用注册。

#### Scenario: 已有注册只显示顶层标签
- **WHEN** Windows 注册包含正确的 DeskKit 按用户动词但缺少级联链接，用户再次从同一路径启动 DeskKit
- **THEN** Explorer 展开该级联后可以选择现有命令
