## 1. Stage 0 骨架

- [x] 1.1 DeskKit.slnx、src/、tests/：dotnet build 和 dotnet test 成功。独立复验分别退出 0，九项目 0 警告、0 错误，两个项目各通过 1 项。
- [x] 1.2 src/DeskKit.App：dotnet publish src/DeskKit.App -c Release -r win-x64 退出 0；运行发布目录的 DeskKit.exe，预期退出 0，用 Get-Item 记录字节数。

## 完成记录

独立复验发布退出 1：vswhere.exe failed to locate Visual Studio with Microsoft.VisualStudio.Component.VC.Tools.x86.x64。发布目录无 DeskKit.exe。安装后需重跑构建、测试、发布及启动验证。
补装后复验（SDK 11.0.100）：dotnet build：0 个警告、0 个错误；dotnet test：两个项目各 1 项通过；dotnet publish src/DeskKit.App -c Release -r win-x64：Generating native code，退出 0。Get-Item 发布目录 DeskKit.exe：1057792 字节；Start-Process -Wait -PassThru：ExitCode 0。
