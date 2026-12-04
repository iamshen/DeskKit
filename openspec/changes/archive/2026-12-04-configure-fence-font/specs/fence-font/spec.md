## ADDED Requirements

### Requirement: 更改格子字体
设置中心 SHALL 提供格子字体选项，用户保存选择后当前格子立即应用。

#### Scenario: 选择等宽字体
- **WHEN** 用户在外观页选中等宽字体并保存
- **THEN** 格子以等宽拉丁字体绘制标题和文件名，保留中文回退，重启后恢复选择。
