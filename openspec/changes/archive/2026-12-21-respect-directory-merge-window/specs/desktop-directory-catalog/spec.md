## ADDED Requirements

### Requirement: 监听批次最低等待时间
目录监听器 SHALL 从首次通知起至少合并 100 ms，不因后续通知重置起点。

#### Scenario: 定时器提前回调
- **WHEN** 单调时钟显示合并窗口尚未到期
- **THEN** 仅重新安排剩余等待并保留全部待发布目录
