## ADDED Requirements

### Requirement: 分段记录真实宿主首次响应
启动实测 SHALL 报告进程创建返回、发现托盘窗口以及首次响应的累计耗时。

#### Scenario: 从新解压目录启动
- **WHEN** 启动真实便携产物
- **THEN** 记录各阶段和最终响应时间，保留超过 500 ms 的样本。
