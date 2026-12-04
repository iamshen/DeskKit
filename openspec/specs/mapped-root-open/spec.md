# mapped-root-open Specification

## Purpose

从桌面映射格子进入子目录浏览文件时，用户可随时使用标题菜单在文件资源管理器中打开当前标签绑定的原始文件夹，同时继续在格子内浏览当前位置。

## Requirements

### Requirement: 打开活动映射标签的原文件夹
桌匣 SHALL 允许从映射格子标题菜单在 Windows 资源管理器中打开活动映射标签的根目录。

#### Scenario: 格子浏览子目录
- **WHEN** 用户已进入映射格子的子目录并选择打开原文件夹
- **THEN** 资源管理器显示映射根目录，格子仍显示当前子目录。
