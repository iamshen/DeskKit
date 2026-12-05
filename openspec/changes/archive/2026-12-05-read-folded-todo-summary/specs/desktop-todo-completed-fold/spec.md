## ADDED Requirements

### Requirement: 折叠筛选一致性
DeskKit SHALL 在自动折叠时以同一数据快照完整显示未完成项和准确的已完成计数。

#### Scenario: 更换筛选或完成状态
- **WHEN** 用户查看全部、今日或指定清单，或在折叠时编辑数据
- **THEN** 完成组计数与显示行遵循同一筛选。搜索定位属于此组的完成项时展开并选中该行。
