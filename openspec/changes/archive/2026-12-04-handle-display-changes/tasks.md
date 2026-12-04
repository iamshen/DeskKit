- [x] 1.1 构建、AOT 并检查自己窗口的层级与客户区尺寸。
- [x] 1.2 从真实发布 EXE 复跑显示桌面、显示通知、同父层位置与尺寸偏移恢复，并读取实际显示器 DPI。

## 本机记录
Windows 11 23H2（22631），SDK 11.0.100。dotnet build：0 警告/错误；dotnet test：8/8；dotnet publish src/DeskKit.App -c Release -r win-x64 退出 0，DeskKit.exe 2149376 字节。tests/smoke/display.ps1 退出 0，Shell.Application.ToggleDesktop 两轮：同一 HWND 4656130，父窗 327868 → 920054 → 327868；每步均核对原生图标在上、宿主可见、1920×1200 及 96 DPI。此轮观测为 23H2 单屏 96 DPI。
整合 f24e675 后，2560×1440 单屏、实测 96 DPI。tests/smoke/display.ps1 返回 0：hwnd=4982468，Progman 327868 和 WorkerW 920054 之间往返两轮；displayNotification=True/False 两个位置尺寸扰动均自动回到父客户区，层序与非零尺寸复核通过。
在 c38ece4 恢复基线上最终复验：dotnet build 0 警告/错误，dotnet test --no-build 8/8，win-x64 AOT 发布 App 3377152 字节、CLI 2866688 字节。display.ps1：HWND 5048852，2560×1440/96 DPI，两轮图标父层切换、显示通知、同父层尺寸位置自恢复均通过。mount/tray/conflicts/single-instance/ping/recovery 均退出 0；恢复探针按 Progman 或 WorkerW 父窗过滤同类的隐藏顶层通知窗。真实恢复输出 early_close_exit=0、两轮 active_watchdogs=1、forced_exit=-1 restored=True、original_hidden=False original_restored=True。
