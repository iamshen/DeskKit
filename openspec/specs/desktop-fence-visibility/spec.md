# desktop-fence-visibility Specification

## Purpose

控制当前会话中全部桌面格子的可见性。使用系统双击时间和距离判定桌面空白处的操作，隐藏后保留映射与监听，并在布局重建及再次显示时恢复同一组内容。

## Requirements

### Requirement: 双击空白切换桌面格子
DeskKit SHALL 在该设置启用时响应桌面空白双击，隐藏或恢复所有当前格子。
#### Scenario: 桌面空白双击
- **WHEN** 连续两个合格点击符合系统双击时间和距离
- **THEN** 当前格子切换可见性，再次双击恢复
#### Scenario: 用户操作普通窗口或关闭此功能
- **WHEN** 点击落在普通窗口或用户关闭双击隐藏
- **THEN** 格子可见性保持原样
