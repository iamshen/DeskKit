## ADDED Requirements
### Requirement: 待办持久化
DeskKit SHALL 在产品数据目录的 deskkit.db 中持久化待办内容、清单和完成状态。
#### Scenario: 跨进程读回
- **WHEN** 用户添加待办并切换完成状态后重新打开数据目录
- **THEN** 同一待办保留内容和清单，可继续恢复为未完成
