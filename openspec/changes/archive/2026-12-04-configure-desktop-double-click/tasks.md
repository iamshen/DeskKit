## 1. 实现与验收

- [x] 1.1 原生开关、应用和布局保存。
- [x] 1.2 正常隔离宿主保存、取消和重启读回。
- [x] 1.3 AOT、回归和归档。

## 实测

- .NET SDK 11.0.100，重放至 b68f96a 后 win-x64 Native AOT 发布退出 0，DeskKit.exe 为 7,015,936 字节。
- `python -B tests/smoke/desktop-double-click-settings.py` 的独立预览和 `--mounted` 的正式零格子临时便携副本均退出 0。默认值、跨页草稿、关闭、取消、进程重启读回、重新开启和其他布局字段保留均通过。
- `dotnet test tests/DeskKit.Core.Tests -c Release --filter FullyQualifiedName~DesktopClickPairTests` 2 项通过，五页原生导航冒烟通过。
- 实际用户桌面保持原样。零格子宿主不接管图标，本案没有向用户桌面投递物理双击。
