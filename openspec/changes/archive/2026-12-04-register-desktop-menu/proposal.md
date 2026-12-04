# 注册可开关的桌面空白右键菜单

提案名称（英文）：`2026-12-04-register-desktop-menu`

创建日期：2026-12-04

## Why

让用户从 Windows 桌面空白处启动常用的桌匣动作，并在需要时关闭菜单。菜单应由 Explorer 展示，由同一登录会话的桌匣主实例执行。

## What Changes

在托盘提供桌面右键菜单开关。每用户静态注册 Windows 经典桌面菜单级联，转交已交付的整理、建格、映射、显示或隐藏及退出动作。

## Capabilities

新增 `desktop-background-menu`。

## Impact

涉及 Shell 注册、App 托盘开关、单实例命令转交及隔离冒烟。便签、Alt+X 和设置中心须在对应产线入口交付后接入。
