# application-shortcut-search Specification

## Purpose

让用户使用桌匣快捷搜索找出 Windows 开始菜单中已发布的应用快捷方式，并使用原生 Shell 默认行为打开选中的应用或查看快捷方式的位置。

## Requirements

### Requirement: 查找并打开应用快捷方式

桌匣 SHALL 在快捷搜索中支持用户与公用开始菜单应用快捷方式。

#### Scenario: 输入应用名称并启动
- **WHEN** 用户在应用分组查询并按 Enter
- **THEN** 面板显示匹配的开始菜单快捷方式，并交由 Windows 打开选中的快捷方式
