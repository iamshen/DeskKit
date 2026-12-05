## ADDED Requirements

### Requirement: 回收退出的图标读取器
DeskKit SHALL 在独立图标读取器退出后释放父进程保存的进程和管道资源。

#### Scenario: 无新请求且读取器空闲退出
- **WHEN** 读取器达到空闲期限并退出
- **THEN** 不等待后续请求即可回收该实例，并保留仍在执行的交换和后续读取器
