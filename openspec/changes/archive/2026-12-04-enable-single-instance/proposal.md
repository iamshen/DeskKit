# 启用桌匣单实例与重复启动唤醒

提案名称（英文）：`2026-12-04-enable-single-instance`

创建日期：2026-12-04

## Why

[M1 桌面宿主父案](../2026-12-04-m1-desktop-host-foundation/tasks.md)的 1.3 需要在后续桌面挂载前确定主实例归属，避免多个进程争用桌面。

## What Changes

启动时持有机器范围内的命名互斥锁。重复启动仅可在当前用户和 Windows 会话中提交唤醒请求。确认为主实例接收后退出；无法递交时以非零状态报告。

## Capabilities

新增 `desktop-single-instance`。

## Impact

涉及 App 启动入口、单实例锁与唤醒管道。真实 AOT 可执行文件为冒烟入口。桌面窗口、托盘和状态查询由 M1 后续子案交付。
