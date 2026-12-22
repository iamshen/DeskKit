## 1. 元数据

- [x] 1.1 修正产品信息，构建及测试。
- [x] 1.2 核对 AOT、公测 ZIP、MSI、发布检查和差异。

## 完成记录

- Windows x64。dotnet build -c Release 0 警告 0 错误，dotnet test -c Release --no-build 通过 Engine 1、Core 71。dotnet publish src/DeskKit.App -c Release -r win-x64 -o publish/normal 退出 0，主程序和 Guard 产品版本 1.0.0+3389c5c…，文件版本 1.0.0.0。
- scripts/release.ps1 -Tag v1.0.22-beta.4 使用本地 WiX 4 退出 0。仅本地演练，未创建标签。两组十帧图标 PASS。解压 ZIP 实测三个 EXE 的 ProductName 均为 DeskKit，ProductVersion 均为 1.0.22-beta.4+3389c5c05c4aacca0f6fdf5f578cd998f377f189，FileVersion 均为 1.0.2204.0。WiX msi decompile 提取 MSI 后逐个比较三份 EXE 的 SHA256 与 ZIP 一致。未运行安装或改动桌面。
- openspec validate 2026-12-22-align-signing-metadata --strict 退出 0。未启用 SignPath 或签署任何二进制。
