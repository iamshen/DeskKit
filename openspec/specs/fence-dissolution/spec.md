# fence-dissolution Specification

## Purpose

用户确认后可解散单个格子及其中的标签，并从桌面或默认桌面格继续访问原来的文件。格子数量变化时，宿主随之接管或归还原生图标，并维护相应的恢复守护进程。

## Requirements

### Requirement: 安全解散格子
桌匣 SHALL 在用户确认后删除所选格子的布局，保留桌面与映射目录内的文件。

#### Scenario: 解散最后一个格子
- **WHEN** 用户确认解散唯一格子
- **THEN** 宿主结束原生图标接管，重新创建格子后恢复守护。
