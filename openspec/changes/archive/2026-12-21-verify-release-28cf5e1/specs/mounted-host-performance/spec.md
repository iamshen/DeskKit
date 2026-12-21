## ADDED Requirements

### Requirement: 文件监听变更的发布回归
发布验收 SHALL 在正式包复验目录合并边界和安装态文件变化的可见时间。

#### Scenario: 监听器原生代码更新
- **WHEN** 正式打包监听器变更
- **THEN** 核对便携 CLI 事件快照、安装态实际像素和升级后的用户数据
