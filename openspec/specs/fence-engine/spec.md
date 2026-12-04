# fence-engine Specification

## Purpose

规范原生格子如何显示用户桌面、公共桌面与映射目录。格子负责持续反映目录变化，支持位置和视图交互，并在重启后按显示器恢复布局和映射关系。

## Requirements

### Requirement: 桌面格子及目录实时视图
DeskKit SHALL 展示用户桌面、公共桌面和文件夹映射，为格子提供布局交互并在重启后恢复布局。
#### Scenario: 目录出现变化
- **WHEN** 当前格子对应目录发生文件增删或重命名
- **THEN** 格子在防抖后显示最新目录内容
#### Scenario: 布局重新打开
- **WHEN** 用户修改格子布局并重启
- **THEN** 当前显示器配置恢复对应的布局和映射
