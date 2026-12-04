# 初始化常规与便携存储目录

提案名称（英文）：`2026-12-04-initialize-storage-paths`

创建日期：2026-12-04

## Why

桌面宿主需要在接管系统桌面前确认数据与日志有可写的存放位置。此案交付 [M1 1.2](../2026-12-04-m1-desktop-host-foundation/tasks.md)。

## What Changes

主程序根据可执行文件同目录的 `portable.flag` 选用存储目录，并在启动时创建、验证目录。初始化失败时显示失败路径并停止启动。

## Capabilities

新增 `storage-paths`。

## Impact

涉及 Core 存储路径、App 启动入口及 Core 单元测试，以真实 Native AOT 主程序复验便携启动。
