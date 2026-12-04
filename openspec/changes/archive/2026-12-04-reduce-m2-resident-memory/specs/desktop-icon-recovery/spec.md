## ADDED Requirements

### Requirement: 原生守护的静置资源

DeskKit SHALL 在等候宿主退出时只保留恢复所需的资源，不影响正常退出与宿主异常终止的恢复行为。

#### Scenario: 宿主与守护均在静置

- **WHEN** 格子宿主及其守护完成初始化并进入空闲
- **THEN** 可从两进程读取真实合计工作集，静置后保留原生图标恢复能力
