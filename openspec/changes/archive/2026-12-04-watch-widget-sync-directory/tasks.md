# 任务

- [x] 1.1 完成独立目录监听、自动登记、重启导入和改配停止，完成 AOT 与真实 Windows 文件事件验证。

## 验收证据

- Windows 11 企业版 22631、.NET SDK 11.0.100。在 `a67c944` 上 `dotnet build DeskKit.slnx --nologo` 无警告或错误，`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项。App 与 CLI 的 win-x64 Native AOT 发布通过。
- `python -X utf8 -B tests/smoke/widget-sync-watch.py` 使用发布版原生托盘验证目录创建和快照重命名事件、后台登记、重启导入、本机分歧时保留现有数据、清除设置停止旧事件。临时目录启动时不可用，恢复后测试通过；覆盖本地目录，未实测网络共享或云盘离线。
- `python -X utf8 -B tests/smoke/widget-sync.py` 手动同步回归通过。运行中的轻办公窗口保持现有数据，安全导入于下次启动，未实现运行中实时替换。
