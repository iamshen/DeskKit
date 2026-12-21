## ADDED Requirements

### Requirement: 目录事件到帧的独立诊断
分段诊断 SHALL 在独立构建上区分监听批次和原生帧提交时间。

#### Scenario: 单映射格独立文件操作
- **WHEN** 对首次可见提交作进一步归因
- **THEN** 以同源时间戳关联相应批次并保留原像素读回判定，不改变正式产品
