## ADDED Requirements
### Requirement: 可预览的确定性归类
系统 SHALL 以只读方式报告桌面条目的目标格子并匹配优先级和排除条件。
#### Scenario: 规则重叠
- **WHEN** 文件匹配多个规则
- **THEN** 返回最高优先级的目标，并附匹配规则 ID
#### Scenario: 排除项
- **WHEN** 文件名命中排除模式
- **THEN** 返回保持格外，源文件原样保留
