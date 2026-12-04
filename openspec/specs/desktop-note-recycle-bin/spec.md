# desktop-note-recycle-bin Specification

## Purpose

便签用户可以从桌面窗口将便签放入回收站，也可以在重新启动桌匣之后通过托盘查看并恢复已删除的便签，避免误删导致正文或关联图片丢失。

## Requirements

### Requirement: 从桌面恢复误删便签
桌匣 SHALL 提供桌面便签软删除和托盘回收站恢复入口。

#### Scenario: 重启后恢复
- **WHEN** 用户移除一张编辑中的便签并在重启后从回收站选择恢复
- **THEN** 同一便签重新显示，保留正文和图片。
