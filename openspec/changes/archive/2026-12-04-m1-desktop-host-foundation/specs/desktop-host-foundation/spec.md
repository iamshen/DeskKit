## ADDED Requirements

### Requirement: 安全接管桌面
宿主 SHALL 在确认桌面层级与恢复机制可用后才接管图标。

#### Scenario: 宿主被强制终止
- **WHEN** 已接管桌面图标的宿主被强制终止
- **THEN** 独立恢复机制自动恢复接管前的图标状态

#### Scenario: 桌面层级无法确认
- **WHEN** 动态探测无法确认目标层
- **THEN** 保持系统桌面可用并报告挂载失败

### Requirement: 查询宿主健康状态
CLI SHALL 通过本地 IPC 验证当前窗口和层级。

#### Scenario: 健康宿主
- **WHEN** 用户执行 deskkit-cli --ping-host
- **THEN** 返回有效窗口和层级检查结果并以 0 退出
