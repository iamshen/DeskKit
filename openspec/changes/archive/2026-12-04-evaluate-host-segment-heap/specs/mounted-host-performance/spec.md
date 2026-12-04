## ADDED Requirements

### Requirement: 宿主堆配置配对验证
DeskKit SHALL 在相同功能及可见布局下评估宿主堆配置对工作集的影响。

#### Scenario: 改变宿主 Win32 堆
- **WHEN** 使用仅堆配置不同的主程序比较静置性能
- **THEN** 交错测量宿主与守护合计工作集、启动到可用时间以及文件与目录变化的可见像素延迟
