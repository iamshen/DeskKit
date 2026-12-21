## ADDED Requirements

### Requirement: 目录合并窗口边界验收
验收 SHALL 使用实际文件变化和目录快照核对临近合并窗口的事件。

#### Scenario: 第二次创建完成于 100 ms 以内
- **WHEN** 用单调时钟确认同一目录两次创建均在 100 ms 内完成
- **THEN** 记录第一份快照是否已包含两项以及后续批次数量
