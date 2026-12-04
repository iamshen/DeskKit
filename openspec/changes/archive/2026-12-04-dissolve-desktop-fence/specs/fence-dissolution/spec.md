## ADDED Requirements

### Requirement: 安全解散格子
桌匣 SHALL 在用户确认后删除所选格子的布局，保留桌面与映射目录内的文件。

#### Scenario: 解散最后一个格子
- **WHEN** 用户确认解散唯一格子
- **THEN** 宿主结束原生图标接管，重新创建格子后恢复守护。
