# 启动时检测桌面工具冲突

提案名称（英文）：`2026-12-04-detect-desktop-conflicts`
创建日期：2026-12-04

## Why

DeskKit 开始接管前应确认当前会话中的桌面工具，避免两个应用同时管理原生桌面图标。本案交付 [M1 父案 1.4](../2026-12-04-m1-desktop-host-foundation/tasks.md)。

## What Changes

- 在正常启动入口检测 WPS 桌面助手、腾讯桌面整理、酷呆桌面和 Stardock Fences 的运行特征。
- 发现冲突后显示具名提示并停止本次启动。检测阶段只读取信息。

## Capabilities

新增 desktop-conflicts。

## Impact

涉及 DeskKit.Host、DeskKit.App 和 Windows 冒烟测试。
