# widget-reminder-responsiveness Specification

## Purpose

确保轻办公提醒在数据库争用时仍保持桌面宿主可响应。数据库查询和投递回执等待由后台处理，操作系统通知和模态提醒在托盘线程按顺序显示，使用者可以继续操作或退出宿主。

## Requirements

### Requirement: 提醒数据库争用时宿主继续响应
桌匣 SHALL 在等待轻办公数据库锁期间继续处理宿主输入与退出。
#### Scenario: 提醒轮询遇到其他写者
- **WHEN** 正常提醒计时器运行时另一个连接持有独占事务
- **THEN** 托盘继续处理窗口消息；释放锁后，仍应投递的提醒可被送达并登记去重
