# 延迟桌面线程的 COM 初始化

提案名称（英文）：2026-12-04-defer-desktop-com-apartment
创建日期：2026-12-04

## Why
M2 宿主与恢复守护工作集离 20 MB 尚差约 0.32–0.53 MB。进程页归因显示 Native AOT 入口预先建立的 STA 带来较多 COM 和远程调用常驻，实际启动时通常只有 Win32 和 Direct2D。

## What Changes
在 Windows 原生线程中运行宿主和预览的消息循环，保留每项系统交互已有的 STA 作用域，并使用同口径采集静置占用与首帧。

## Capabilities
增加 desktop-host-foundation 的桌面线程和 COM 生命周期约定。

## Impact
DeskKit.exe 宿主及隔离预览的入口线程。格子、托盘、目录选择、原生菜单、文件拖出与组件入口沿用各自的系统接口。
