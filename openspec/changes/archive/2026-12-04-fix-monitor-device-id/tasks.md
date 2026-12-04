## 1. 修复显示器设备名

- [x] 1.1 修正 Unicode 结构并运行隔离 AOT 枚举回归。
- [x] 1.2 完成解决方案构建、测试和 App 原生发布。

## 完成记录

Windows 11 22631，.NET SDK 11.0.100，基于 `6f89852`。

- 修复前运行 `./tests/smoke/layout-display-device.ps1`，原生测试进程退出 3，打印 `primary-device=\ win32-device=\\.\DISPLAY113`。
- 修复后重复同一命令，测试进程退出 0，打印 `primary-device=\\.\DISPLAY113 win32-device=\\.\DISPLAY113`。
- `dotnet build` 退出 0，0 警告、0 错误。`dotnet test` 退出 0，17 项通过。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0，原生 App 3,943,424 字节。
