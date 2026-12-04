- [x] 1.1 AOT 发布并核对托盘注册。
- [x] 1.2 从实际 Windows Shell 验证重启、退出及图标删除。

## 实测记录
Windows 11 22631，SDK 11.0.100，dotnet build 0 警告/错误，dotnet test 8 项通过，dotnet publish src/DeskKit.App -c Release -r win-x64 退出 0，DeskKit.exe 2157568 字节。tests/smoke/tray.ps1 复跑输出 pid=22320 firstTray=4721666 restartedTray=3475074 exit=0 iconsRemoved=True。脚本通过 WM_COMMAND 执行菜单动作并从 Shell_NotifyIconGetRect 核验同一 PID 的新旧图标注册和删除。未人工点击通知区菜单，也未重启用户 Explorer。
