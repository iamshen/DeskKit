## ADDED Requirements

### Requirement: 批量恢复便签位置
DeskKit SHALL 在一次批量恢复中根据同一显示拓扑放置所有便签，并分别解析每张便签保存的显示器和位置。

#### Scenario: 同一宿主恢复多张便签
- **WHEN** 启动时存在多张已保存的便签
- **THEN** 获取一次当前显示器列表用于本轮恢复，后续显示变化仍按新拓扑处理。
