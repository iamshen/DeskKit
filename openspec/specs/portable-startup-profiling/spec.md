# portable-startup-profiling Specification

## Purpose

便携桌面宿主的启动实测需要能定位耗时发生在哪一阶段。在隔离目录运行同一原生产品，记录进程创建、托盘可见和真正响应消息的时间并保留异常样本。

## Requirements

### Requirement: 分段记录真实宿主首次响应
启动实测 SHALL 报告进程创建返回、发现托盘窗口以及首次响应的累计耗时。

#### Scenario: 从新解压目录启动
- **WHEN** 启动真实便携产物
- **THEN** 记录各阶段和最终响应时间，保留超过 500 ms 的样本。
