## ADDED Requirements

### Requirement: 按项目角色派发任务
主控 SHALL 按 DeskKit 的 AGENTS.md 选择角色对应的模型和推理强度，并决定复杂问题的升级方式。

#### Scenario: 分别委派实现与独立验收
- **WHEN** 主控将已定范围的实现和独立验收委派给子 Agent
- **THEN** 两者分别使用项目规定的实现配置与验收配置
