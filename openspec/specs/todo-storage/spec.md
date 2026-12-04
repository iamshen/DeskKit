# todo-storage Specification

## Purpose

待办事项使用产品数据目录的 SQLite 数据库按清单存储，支持新增、读取、勾选完成与恢复未完成。多个进程或连续启动读取相同状态，同时保留轻办公套件的其他数据。

## Requirements

### Requirement: 待办持久化
DeskKit SHALL 在产品数据目录的 deskkit.db 中持久化待办内容、清单和完成状态。
#### Scenario: 跨进程读回
- **WHEN** 用户添加待办并切换完成状态后重新打开数据目录
- **THEN** 同一待办保留内容和清单，可继续恢复为未完成
