# 安全接管与恢复桌面图标

提案名称（英文）：`2026-12-04-recover-desktop-icons`

创建日期：2026-12-04

## Why

只有在可原样归还原生桌面时，DeskKit 才能接管图标。此案对应 [M1 1.8](../2026-12-04-m1-desktop-host-foundation/tasks.md)。

## What Changes

增加持久快照、独立守护进程与启动补偿。保留初始已隐藏的桌面偏好。

## Capabilities

新增 `desktop-icon-recovery`。

## Impact

涉及 Host 的 Shell 状态和守护进程、App 的启动与退出顺序、Windows 桌面冒烟测试。
