## ADDED Requirements

### Requirement: 四窗分配归因

性能诊断 SHALL 分别记录操作分配与全进程工作集。

#### Scenario: 定位四窗临时分配

- **WHEN** 测量初次四窗及搜索设置开闭的托管分配
- **THEN** 按操作标注线程累计字节、进程累计字节和自然收集次数，并单独报告工作集
