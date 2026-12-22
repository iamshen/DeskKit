# integrate-desktop-primary-menu Specification

## Purpose

安装版通过受信任的包标识在系统桌面空白处提供 DeskKit 一级菜单，保留用户开关和升级状态，在标识不可用时提供经典菜单入口。

## Requirements

### Requirement: 桌面空白处首次右键显示 DeskKit
DeskKit SHALL 安装版首次安装默认启用，保留明确关闭。一级显示“DeskKit”，常用命令按新建格子、便签、映射、最近、整理、搜索、日历、设置和退出分组。复用现有命令邮箱。

#### Scenario: 现代菜单首层
- **WHEN** 在支持的 Win11 上启用集成，首次右键桌面空白处
- **THEN** 直接看见 DeskKit，展开后能执行命令。普通文件夹、文件右键和系统命令不受影响

#### Scenario: 禁用、升级与卸载
- **WHEN** 用户关闭后升级或卸载
- **THEN** 关闭状态不被重置，卸载只移除 DeskKit 所有的注册，经典菜单无重复项
