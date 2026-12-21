## ADDED Requirements

### Requirement: 快捷搜索句柄趋势

分析重复查询的句柄增长时 SHALL 区分句柄类型并保留长期采样。

#### Scenario: 连续关闭搜索

- **WHEN** 逐次取得搜索结果并关闭窗口
- **THEN** 在同一宿主内报告多轮句柄类型计数、管道增量及静置结果
