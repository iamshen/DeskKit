# 验证真实部署的四窗工作集和桌面图标恢复

提案名称：2026-12-04-measure-installed-desktop-host
创建日期：2026-12-04

## Why
主机组合夹具使用安全挂载入口，仅启动真实守护，保留真实桌面图标。需要另测真实部署、常规进程和图标接管路径。

## What Changes
在 Windows Sandbox 安装实际用户级 MSI，从常规程序入口测量四窗工作集和首次可用时间；分别检查正常退出与强杀后，Windows 的实际图标偏好与 Explorer 列表是否恢复。

## Capabilities
- widget-residency

## Impact
只新增隔离验收。关联 [驻留测量父案](../../2026-12-04-release-host-idle-resources/tasks.md)。
