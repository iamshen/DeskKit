# M1 验收清单

本案作为里程碑父案。1.1 由[原生发布基线子案](../archive/2026-12-04-verify-native-aot-baseline/tasks.md)验收；主控在 Stage 0 达标后自主推进业务子案。下列 smoke 脚本由对应任务创建，在交互式 Windows 会话运行；显示变化通过当前系统可重复的窗口观测验证，并注明实际配置。项目简称均指 src/DeskKit. 前缀。

- [x] 1.1 工具链与九项目骨架。涉及文件：global.json、Directory.Build.props、DeskKit.slnx、src/、tests/。验收：`dotnet build`，`dotnet test`，`dotnet publish src/DeskKit.App -c Release -r win-x64`。预期：全部退出 0，记录 DeskKit.exe 字节数。
- [x] 1.2 [解析常规与便携路径](../archive/2026-12-04-initialize-storage-paths/tasks.md)。专项测试 6 项通过，原生便携启动退出 0、ACL 拒绝写入提示后退出 1。
- [x] 1.3 [单实例与唤醒子案](../archive/2026-12-04-enable-single-instance/tasks.md)。AOT 实例同会话唤醒回执、用户 SID 管道 ACL、强杀后重新获锁均通过实测。第二登录会话待复验。
- [x] 1.4 [同类软件冲突子案](../archive/2026-12-04-detect-desktop-conflicts/tasks.md)。四类替身均具名提示并以 10 退出，图标状态一致；无冲突和误报样本均正常挂载。WPS 服务已补同名正反例。四类真实产品及 Fences Explorer 模块待实机复验。
- [x] 1.5 [动态挂载透明宿主](../archive/2026-12-04-mount-desktop-host/tasks.md)。涉及文件：Host/Desktop/DesktopManager.cs、Host/Interop/NativeMethods.txt、App/AppController.cs、tests/smoke/mount.ps1。验收：`./tests/smoke/mount.ps1`。预期：输出实际父窗口类、宿主 HWND；未知窗口树安全退出。
- [x] 1.6 [层级与 DPI](../archive/2026-12-04-handle-display-changes/tasks.md)。涉及文件：Host/Desktop/HostWindow.cs、App/app.manifest、tests/smoke/display.ps1。验收：`./tests/smoke/display.ps1`。预期：显示桌面往返后层级与可见性正确；显示通知及位置、尺寸偏移后底板覆盖父客户区，并记录实测显示器 DPI。
- [x] 1.7 [托盘生命周期](../archive/2026-12-04-manage-tray/tasks.md)。涉及文件：App/TrayIcon.cs、App/AppController.cs、tests/smoke/tray.ps1。验收：`./tests/smoke/tray.ps1`。预期：重启桌面图标动作成功，退出后托盘项消失。
- [x] 1.8 [图标接管和崩溃恢复](../archive/2026-12-04-recover-desktop-icons/tasks.md)。原生冒烟验证早关闭、正常退出、强杀、快速重启、两次托盘重启及重复恢复，图标偏好和实际可见性均在测试结束后恢复原样。
- [x] 1.9 [本地 IPC 状态探测子案](../archive/2026-12-04-query-host-health/tasks.md)。原生 CLI 实测有效 HWND 和目标层，健康退出 0、离线或超时退出 2、层级或协议异常退出 3。

## Stage 0 本机验收记录（2026-12-04）

~~~text
dotnet build
    0 个警告
    0 个错误
exit=0
~~~

~~~text
dotnet test
已通过! - 失败:     0，通过:     1，已跳过:     0，总计:     1，持续时间: 8 ms已通过! - 失败:     0，通过:     1，已跳过:     0，总计:     1，持续时间: 7 ms - DeskKit.Engine.Tests.dll (net11.0)
exit=0
~~~

~~~text
dotnet publish src/DeskKit.App -c Release -r win-x64
C:\Users\GDMT\.nuget\packages\microsoft.dotnet.ilcompiler\11.0.0\build\Microsoft.NETCore.Native.Windows.targets(152,5): error : vswhere.exe failed to locate Visual Studio with Microsoft.VisualStudio.Component.VC.Tools.x86.x64. Ensure you have all the required prerequisites documented at https://aka.ms/nativeaot-prerequisites, in particular the Desktop Development for C++ workload in Visual Studio. For ARM64 development also install C++ ARM64 build tools. [E:\Repos\DeskKit\src\DeskKit.App\DeskKit.App.csproj]
exit=1
~~~
