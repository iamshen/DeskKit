# layout-monitor-identity Specification

## Purpose

让桌面格子布局使用操作系统返回的完整显示器设备名匹配现有快照，避免原生发布后的设备名截断和错误回退。

## Requirements

### Requirement: 读取 Windows 显示器设备名

桌匣的原生发布包 SHALL 使用操作系统在 `MONITORINFOEXW` 返回的完整设备名识别显示器。

#### Scenario: 扫描已连接的主屏
- **WHEN** 原生发布包枚举当前显示器
- **THEN** 主屏的设备名与 `GetMonitorInfoW` 返回的 Unicode 字符串相同
