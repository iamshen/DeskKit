## ADDED Requirements

### Requirement: 从回退显示的格子拖放标签
DeskKit SHALL 以已呈现格子的原布局快照办理标题合并和标签拆出。

#### Scenario: 离线设备的两个格子显示在主屏
- **WHEN** 用户将一格标题拖入另一格并将标签拖出到主屏
- **THEN** 合并写回相应原布局，拆出按释放点在当前屏创建格子，映射路径和标签内容保持
