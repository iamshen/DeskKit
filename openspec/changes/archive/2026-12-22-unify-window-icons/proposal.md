# 统一 DeskKit 窗口图标

## Why
公测用户在任务栏看到系统默认图标。主程序文件和托盘虽有产品图形，但自有窗口没有提供图标句柄，独立更新进程也没有应用图标资源。

## What Changes
窗口类、对话框、提示与更新进程使用同一份 DeskKit 图标，随 v1.0.22-beta.2 交付。

## Capabilities
### Modified Capabilities
- deskkit-app-icon

## Impact
App、Host、Cli、图标冒烟与 README 下载链接。
