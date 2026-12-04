# local-delivery Specification

## Purpose

TBD - created by archiving change 2026-12-04-standardize-local-delivery. Update Purpose after archive.

## Requirements

### Requirement: 单任务本地交付
主控 SHALL 将每个独立成果绑定一份提案并在验收通过后本地交付。

#### Scenario: 验收通过
- **WHEN** 主控已复核实测证据及范围
- **THEN** 一次提交并快进合并到 main

#### Scenario: 验收失败
- **WHEN** 必需验收失败
- **THEN** 保留未勾选状态并继续排障
