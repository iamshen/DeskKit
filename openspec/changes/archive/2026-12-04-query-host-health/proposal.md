# 查询桌面宿主健康状态

提案名称（英文）：`2026-12-04-query-host-health`

创建日期：2026-12-04

## Why

[M1 1.9](../2026-12-04-m1-desktop-host-foundation/tasks.md)需要从桌匣外部验证宿主窗口及桌面层级，供冒烟验证和故障诊断。

## What Changes

沿用单实例管道新增 `PING 1`，返回实时窗口状态。CLI 的 `--ping-host` 输出单行 JSON，并以退出码区分健康、不可达和异常状态。

## Capabilities

新增 `desktop-host-health`。

## Impact

涉及 Core 的共享协议和管道、App 的请求分发、Host 的桌面状态采样与 Cli 的调用入口。依赖 M1 的单实例和桌面挂载。
