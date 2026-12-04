## ADDED Requirements
### Requirement: 原生文件拖出
DeskKit SHALL 为格子中的真实文件提供标准 OLE 文件拖放，支持外部目标读取 CF_HDROP 路径。
#### Scenario: 拖入外部目标
- **WHEN** 用户从格子内文件开始拖动并在接受文件的目标释放
- **THEN** 目标可读取实际文件路径，取消操作保留原文件及格子布局
