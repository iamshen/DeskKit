# global-rollup-delay Specification

## Purpose

外观页提供统一的自动折叠等待时间，供未单独指定延迟的桌面格子使用。用户可在既有格子上覆盖该时间，保存并重启后继续使用对应设置。

## Requirements

### Requirement: 配置全局自动折叠延迟
桌匣 SHALL 在外观设置中提供自动折叠延迟，保留单格显式覆盖。

#### Scenario: 调整继承延迟
- **WHEN** 用户保存新的全局自动折叠延迟
- **THEN** 现有继承格子使用新延迟，单格覆盖在保存和重启后维持。
