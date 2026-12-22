# audit-secondary-dialogs Specification

## Purpose

为此前只有代码核对记录的原生弹窗提供同一入口和数据条件下的截图依据，让读者区分已经修正的状态、保留原样的提示和仍需实机验证的条件。

## Requirements

### Requirement: 补齐原生弹窗实拍

审计记录必须（MUST）区分原版、修复版、保留项、模拟数据与硬件缺口，并提供实际截图。

#### Scenario: 从原生入口核对

- **WHEN** 核对图片文件和文档链接，记录来源及限制。
- **THEN** 审计记录必须（MUST）区分原版、修复版、保留项、模拟数据与硬件缺口，并提供实际截图。
