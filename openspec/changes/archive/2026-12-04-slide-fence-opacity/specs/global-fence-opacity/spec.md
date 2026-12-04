## ADDED Requirements

### Requirement: 原生不透明度滑块
外观页 SHALL 提供可通过鼠标及键盘调整的 0 至 100% 滑块，和百分数输入同步。

#### Scenario: 从键盘调整
- **WHEN** 用户操作滑块后保存
- **THEN** 百分数更新并生效，取消则保留原设置。
