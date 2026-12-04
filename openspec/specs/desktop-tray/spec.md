# desktop-tray Specification

## Purpose

桌匣通过 Windows 原生通知区域提供独立于底板的用户入口，以便在不强制结束宿主进程的情况下重建图标视图，或正常释放桌面资源并安全退出。

## Requirements

### Requirement: 托盘管理宿主
系统 SHALL 提供原生托盘菜单以重启桌面图标或正常退出桌匣。
#### Scenario: 重启桌面图标
- **WHEN** 用户选择重启菜单项
- **THEN** 释放本轮桌面资源并建立新的底板
#### Scenario: 退出
- **WHEN** 用户选择退出菜单项
- **THEN** 释放桌面资源并删除托盘图标
