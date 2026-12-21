## ADDED Requirements

### Requirement: 桌面验收的沙盒生命周期
DeskKit 自动化 SHALL 串行使用 Windows 沙盒，启动前及结束后均确认启动器和客户端已退出。

#### Scenario: 前一轮仍有窗口
- **WHEN** 检出其他启动器、客户端、未知弹窗或超时
- **THEN** 停止新增实例，保留不属于本轮的窗口，记录失败并排查
