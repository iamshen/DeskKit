# 托盘管理桌面宿主
提案名称：2026-12-04-manage-tray
创建日期：2026-12-04
## Why
桌面底板位于原生图标后方，需要一个可访问的系统入口，使用户能在不终止 Explorer 或手动强杀进程的情况下重建桌面图标并正常退出桌匣。
## What Changes
通过 Shell_NotifyIconW 注册托盘，在隐藏通知窗响应菜单、重建与退出，并在 TaskbarCreated 后重新注册。
## Capabilities
desktop-tray
## Impact
App/TrayIcon.cs、App/Program.cs 和 tests/smoke/tray.ps1。
