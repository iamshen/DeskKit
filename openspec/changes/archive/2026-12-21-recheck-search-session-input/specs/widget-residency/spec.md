## ADDED Requirements

### Requirement: 快捷搜索进程命令调度实测
独立搜索进程的诊断 SHALL 区分命令等候与实际搜索任务，测量进程树合计。

#### Scenario: 实际热键查询
- **WHEN** 比较宿主内搜索与独立输入线程
- **THEN** 记录首条可见结果延迟、搜索开启和关闭后的工作集以及桌面恢复
