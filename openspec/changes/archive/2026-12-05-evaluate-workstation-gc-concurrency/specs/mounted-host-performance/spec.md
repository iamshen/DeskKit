## ADDED Requirements

### Requirement: 工作站 GC 并发模式对照

四窗性能诊断 SHALL 以有效运行模式为准，按单变量比较工作集和实际界面响应。

#### Scenario: 同源工作站 GC 并发对照

- **WHEN** Native AOT 的工作站后台收集实际启用且可以切换
- **THEN** 验收应记录实际后台收集、完整四窗驻留、用户操作延迟与恢复
