# local-delivery Specification

## Purpose

规定 DeskKit 主控如何为一个可独立验收的成果立项，如何记录实际构建、测试和实机验证结果，以及通过验收后怎样将限定范围内的变更提交并快进合并到本地集成分支。

## Requirements

### Requirement: 单任务本地交付
主控 SHALL 将每个独立成果绑定一份提案并在验收通过后本地交付。

#### Scenario: 验收通过
- **WHEN** 主控已复核实测证据及范围
- **THEN** 一次提交并快进合并到 main

#### Scenario: 验收失败
- **WHEN** 必需验收失败
- **THEN** 保留未勾选状态并继续排障

### Requirement: 归档后复核正式规范
主控 SHALL 在提交前对归档后的正式规范执行严格校验。

#### Scenario: 归档新能力
- **WHEN** CLI 同步新能力至正式规范
- **THEN** 用途明确且全量严格校验通过

### Requirement: 按项目角色派发任务
主控 SHALL 按 DeskKit 的 AGENTS.md 选择角色对应的模型和推理强度，并决定复杂问题的升级方式。

#### Scenario: 分别委派实现与独立验收
- **WHEN** 主控将已定范围的实现和独立验收委派给子 Agent
- **THEN** 两者分别使用项目规定的实现配置与验收配置
