## ADDED Requirements

### Requirement: 便签正文字号可独立调整
桌面便签 SHALL 以 96 DPI 为基准提供 12 至 20 px 正文字号，默认 14 px，并独立保存。

#### Scenario: 选择字号后重新启动
- **WHEN** 用户更改一张便签字号后重启
- **THEN** 这张便签恢复所选字号，其他便签维持原值。
