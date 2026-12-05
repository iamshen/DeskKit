## ADDED Requirements

### Requirement: 在实际安装路径诊断慢像素观察
测量夹具 SHALL 能对无帧提交信号的正常 MSI 路径保留文件操作、PrintWindow 区间与实际匹配证据。

#### Scenario: 正常 MSI 文件增删像素上界超限
- **WHEN** 显式启用诊断并执行原有文件增删像素验收
- **THEN** 保留同一 QPC 的操作及每次观察时序，并沿用 200 ms 上界判定
