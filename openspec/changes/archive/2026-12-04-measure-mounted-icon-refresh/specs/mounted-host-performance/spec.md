## ADDED Requirements

### Requirement: 挂载格子完整图标可见耗时
挂载组合探针 SHALL 记录从目录创建到完整 Shell 图标像素出现的耗时。

#### Scenario: 首项由文本文档变为目录
- **WHEN** 隔离映射目录新增排序首位的文件夹
- **THEN** 探针分别测量文件名和完整图标显示，并核对删除后首项像素恢复。
