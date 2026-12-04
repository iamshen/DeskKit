# shell-integration Specification

## Purpose

定义桌面整理与 Windows Shell 的协作方式，使格子使用规则展示原路径，并把文件菜单、跨进程拖放和桌面空白菜单动作分别交给系统接口及同一会话的宿主。

## Requirements

### Requirement: 桌面整理和 Windows Shell 操作
DeskKit SHALL 保持桌面和映射文件的实际身份，按规则呈现桌面文件，并为操作使用 Windows 原生 Shell 菜单及标准文件拖放数据。

#### Scenario: 一键整理与文件操作
- **WHEN** 用户整理桌面并从格子操作一个文件
- **THEN** 格子按规则呈现文件，文件右键交给原生 Shell 菜单，拖出提供原路径的 CF_HDROP

#### Scenario: 已启用桌面菜单
- **WHEN** 用户使用 DeskKit 的桌面空白右键级联菜单
- **THEN** DeskKit 将受支持的命令提交给当前会话宿主
