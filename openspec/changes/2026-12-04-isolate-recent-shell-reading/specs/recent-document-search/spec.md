## ADDED Requirements

### Requirement: 限制最近文档读取驻留

DeskKit SHALL 在短生命周期进程中读取系统 Recent 链接，保持主宿主的最近历史合并、顺序和去重，并在搜索关闭后取消未完成的读取。

#### Scenario: 系统读取不可用

- **WHEN** 系统 Recent 读取失败或者超时
- **THEN** 仍可从相同搜索入口获得 DeskKit 的本地最近记录
