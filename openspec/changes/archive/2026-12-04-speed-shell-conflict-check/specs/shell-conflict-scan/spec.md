## ADDED Requirements

### Requirement: 在启动时快速筛选 Fences 模块
宿主 SHALL 检查真实 Shell 的已加载模块并核验候选的厂商，仅在快照不可用时回退原有枚举。

#### Scenario: Explorer 模块较多
- **WHEN** 启动并探测 Shell 冲突
- **THEN** 只对名称匹配的 Fences 模块读取版本信息。
