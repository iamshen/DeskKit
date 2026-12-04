# fence-manual-sort Specification

## Purpose

用户可以在同一桌面格的网格和列表中拖动项目，按标签页和目录保存手动显示顺序，继续从任意排序模式把文件交给支持 Shell 拖放的应用。

## Requirements

### Requirement: 格子手动拖拽排序

格子 SHALL 提供独立于自动排序方式的手动模式，支持在网格和列表内拖动文件的显示顺序。手动排序 SHALL 随标签和目录持久化。

#### Scenario: 在格子内调整文件顺序

- **WHEN** 用户选择手动排序并在当前格内容区放开拖动的项目
- **THEN** 格子按调整后的顺序显示，重启与目录刷新后继续使用已保存顺序
- **AND** 新发现的文件按名称追加，文件和目录本身保留

#### Scenario: 向格子外拖动文件

- **WHEN** 文件在拖动中越过格子窗口边界
- **THEN** 窗口走原有 Shell OLE 拖放并保留 CF_HDROP 路径
