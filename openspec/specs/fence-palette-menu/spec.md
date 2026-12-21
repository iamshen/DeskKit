# fence-palette-menu Specification

## Purpose

用户通过格子标题菜单选择单格配色，以颜色区分不同格子的内容。可随时恢复跟随全局配色，继续使用该格子的其他外观设置，并在重新打开时恢复选择。

## Requirements

### Requirement: 单格配色选择
格子标题菜单 SHALL 提供七套桌面配色、六套传统配色及跟随全局的选择。

#### Scenario: 用户恢复继承
- **WHEN** 用户先指定单格配色，再选择跟随全局
- **THEN** 此格子使用当前全局配色，原有其他覆盖和其他格子保持各自外观。
