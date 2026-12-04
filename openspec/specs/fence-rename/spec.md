# fence-rename Specification

## Purpose

用户可通过原生格子标题菜单为现有格子命名，区分用途相近的收纳区域。名称随布局保存并在重启后恢复，格子的文件来源、映射关系和稳定身份各自保留。

## Requirements

### Requirement: 标题菜单重命名
格子 SHALL 提供重命名入口，保留稳定的格子 ID、标签及源文件。

#### Scenario: 修改映射格子标题
- **WHEN** 用户输入新标题并保存
- **THEN** 窗口显示新标题，重启后继续显示同名，映射的文件夹名称不变。
