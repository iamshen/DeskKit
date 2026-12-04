## 1. 实现与验收

- [x] 1.1 常规页显示当前解析结果与数据目录入口。
- [x] 1.2 无真实配置写入的 Windows 原生验收。
- [x] 1.3 Native AOT、回归与归档。

## 实测

- .NET SDK 11.0.100，Release 构建零警告与错误。Win-x64 Native AOT 发布 6,991,872 字节的 DeskKit.exe。
- `dotnet test tests/DeskKit.Core.Tests -c Release --filter FullyQualifiedName~PathResolverTests` 通过 6 项，涵盖便携和常规路径及同名目录。
- `python -X utf8 -B tests/smoke/active-data-directory.py` 退出 0。正常便携副本通过零格子布局保留实际 Explorer 图标；原生常规页显示可选中的只读路径，Windows Shell 确实打开包含中文、空格和井号的当前临时目录。

- 重放至 5745383 后，保留外观滑块与日历接线，最终 Native AOT 为 7,004,672 字节。便携数据目录和五页导航原生冒烟通过。
