## ADDED Requirements

### Requirement: 首帧离群的分段观测
DeskKit SHALL 能从隔离安全挂载夹具同时检视首帧原生提交、真实图标数、同步观察和宿主可用。

#### Scenario: 短启动基线交替启用同步
- **WHEN** 同一已发布原生 binary 在独立便携资料目录交替启用同步
- **THEN** 脚本保留各阶段 QPC 以及真实首帧图标数，守护与恢复在各轮结束时仍可复核
