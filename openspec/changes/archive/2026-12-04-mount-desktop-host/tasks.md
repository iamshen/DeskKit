- [x] 1.1 验证 OpenSpec，构建及 AOT 发布。
- [x] 1.2 从产品入口实测挂载与关闭，复核图标层及原生桌面状态。
## 完成记录
Windows 11 23H2 22631，SDK 11.0.100，独立开发基线：dotnet build 0 警告/错误；dotnet test 2/2；dotnet publish src/DeskKit.App -c Release -r win-x64 退出 0，DeskKit.exe 1080320 字节。tests/smoke/mount.ps1 从真实发布 EXE 读回 parentClass=Progman parent=327868 hwnd=3671678 icons=131388 exit=0；隔离空桌面进程 emptyDesktopExit=3。24H2+ 差异与显示交互由父案跟踪。
整合 89f193f 后复验：AOT DeskKit.exe 2147840 字节；mount.ps1 输出 parentClass=Progman parent=327868 hwnd=5179950 icons=131388 exit=0、emptyDesktopExit=3。管道与桌面消息泵并行，关闭后取消监听。
