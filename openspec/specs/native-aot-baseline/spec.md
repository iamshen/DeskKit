# native-aot-baseline Specification

## Purpose

提供 DeskKit 的 Windows x64 可复现工程基线，要求仓库内九个项目使用指定版本的 SDK 构建，并通过真实原生链接和可执行文件启动验证后再开展宿主开发。

## Requirements

### Requirement: 原生编译基线
解决方案 SHALL 使用 .NET 11 与 CsWin32 发布 win-x64 原生主程序。

#### Scenario: 发布空壳
- **WHEN** 在具备 C++ 桌面开发工具的 Windows x64 上执行 Release 发布
- **THEN** 命令退出 0，生成可运行的 DeskKit.exe 并记录字节数
