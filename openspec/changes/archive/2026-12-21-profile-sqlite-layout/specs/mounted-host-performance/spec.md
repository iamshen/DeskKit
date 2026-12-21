## ADDED Requirements

### Requirement: SQLite 代码布局的实测依据
SQLite 布局评估 SHALL 区分训练数据、实际读取路径和最终产品载荷。

#### Scenario: 按训练数据优化
- **WHEN** 评估针对特定工作负荷构建的原生组件
- **THEN** 保留源码、编译选项、兼容性及工作集实测，并标明结果适用范围
