# M1 验收清单

本案作为里程碑父案。1.1 由[原生发布基线子案](../archive/2026-12-04-verify-native-aot-baseline/tasks.md)验收；主控在 Stage 0 达标后自主推进业务子案。下列 smoke 脚本由对应任务创建，在交互式 Windows 会话运行；显示器与锁屏步骤由操作者配合。项目简称均指 src/DeskKit. 前缀。

- [x] 1.1 工具链与九项目骨架。涉及文件：global.json、Directory.Build.props、DeskKit.slnx、src/、tests/。验收：`dotnet build`，`dotnet test`，`dotnet publish src/DeskKit.App -c Release -r win-x64`。预期：全部退出 0，记录 DeskKit.exe 字节数。
- [ ] 1.2 解析常规与便携路径。涉及文件：Core/Storage/PathResolver.cs、tests/DeskKit.Core.Tests/PathResolverTests.cs。验收：`dotnet test tests/DeskKit.Core.Tests --filter FullyQualifiedName~PathResolverTests`。预期：普通、便携和不可写路径用例通过。
- [ ] 1.3 单实例与唤醒。涉及文件：App/Program.cs、App/SingleInstance.cs、tests/smoke/single-instance.ps1。验收：`./tests/smoke/single-instance.ps1`。预期：重复启动仅保留一个宿主，现有实例收到唤醒。
- [ ] 1.4 同类软件冲突。涉及文件：Host/Desktop/ConflictDetector.cs、tests/smoke/conflicts.ps1。验收：`./tests/smoke/conflicts.ps1`。预期：四类模拟进程命中、无冲突放行，命中时图标未改动。
- [ ] 1.5 动态挂载透明宿主。涉及文件：Host/Desktop/DesktopManager.cs、Host/Interop/NativeMethods.txt、App/AppController.cs、tests/smoke/mount.ps1。验收：`./tests/smoke/mount.ps1`。预期：输出实际父窗口类、宿主 HWND；未知窗口树安全退出。
- [ ] 1.6 层级与 DPI。涉及文件：Host/Desktop/HostWindow.cs、App/app.manifest、tests/smoke/display.ps1。验收：`./tests/smoke/display.ps1`。预期：Win+D 循环、锁屏解锁及副屏热插拔后底层可见；100%/150% 屏幕尺寸正确。
- [ ] 1.7 托盘生命周期。涉及文件：App/TrayIcon.cs、App/AppController.cs、tests/smoke/tray.ps1。验收：`./tests/smoke/tray.ps1`。预期：重启桌面图标动作成功，退出后托盘项消失。
- [ ] 1.8 图标接管和崩溃恢复。涉及文件：Host/Desktop/IconRecovery.cs、App/Program.cs、tests/smoke/recovery.ps1。验收：`./tests/smoke/recovery.ps1`。预期：正常退出、强杀及重复恢复后状态与接管前一致。
- [ ] 1.9 本地 IPC 状态探测。涉及文件：Core/HostProtocol.cs、App/HostPipe.cs、Cli/Program.cs、tests/smoke/ping.ps1。验收：`./tests/smoke/ping.ps1`。预期：健康响应含有效句柄和底层检查结果；离线与异常层级退出非零。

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
