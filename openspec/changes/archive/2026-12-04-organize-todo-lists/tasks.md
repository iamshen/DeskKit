# 任务

- [x] 1.1 交付实际待办面板的清单筛选、新建、移动、空清单和旧数据读回，完成构建、测试、Native AOT 与隔离原生冒烟。

## 验收证据

- Win11 企业版 22631，.NET SDK 11.0.100，基线 `f9f615d`。`dotnet build DeskKit.slnx --nologo` 无警告或错误，`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 和 `dotnet publish src/DeskKit.Cli -c Release -r win-x64` 退出 0。App Native AOT 的 `DeskKit.exe` 为 5,539,328 字节。
- `powershell -NoProfile -ExecutionPolicy Bypass -File tests/smoke/todo-panel.ps1` 通过真实托盘命令、MSAA 筛选与对话框标签、鼠标正文选择、点击勾选框/空格勾选、跨清单移动、已完成筛选、今日/明日本地午夜边界、旧和空清单重启读回。`python tests/smoke/todo-storage.py` 通过原始 CLI JSON 及 SQLite 持久化回归。
