## ADDED Requirements

### Requirement: 映射格拖放目标注册开销

映射格 SHALL 保持标准 Windows OLE 接收及 Shell 原生传输，并能用同一可见布局比较注册后的原始工作集。

#### Scenario: 可见映射格接受标准 Shell 文件

- **WHEN** 映射格作为 OLE 目标注册，用户拷贝或移动 Shell 文件
- **THEN** Windows 原生处理该操作，取消、隐藏或失效后按仍有效的注册状态处理并释放原目标
