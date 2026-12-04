## ADDED Requirements

### Requirement: 同源原生守护可重复构建

发布构建 SHALL 在源码和工具链相同的条件下生成字节一致的 DeskKit.Guard.exe。

#### Scenario: 独立构建守护

- **WHEN** 在不同时间和输出目录重建守护
- **THEN** 两个 EXE 的 SHA-256 相同。
