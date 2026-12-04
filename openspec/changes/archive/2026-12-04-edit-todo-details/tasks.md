# 任务

- [x] 1.1 交付原生待办属性编辑、期限展示、优先级排序和重启读回，通过构建、Native AOT、测试及原生隔离冒烟。

## 验收证据

- Windows 11 企业版 22631、.NET SDK 11.0.100、基线 `3207ccb`。`dotnet build DeskKit.slnx --nologo` 退出 0，0 警告、0 错误；`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项。
- App 和 CLI 的 `dotnet publish -c Release -r win-x64` 均完成 Native AOT，`DeskKit.exe` 为 5,562,880 字节。
- `powershell -NoProfile -ExecutionPolicy Bypass -File tests/smoke/todo-panel.ps1` 退出 0。从真实待办窗口用 F2 和编辑按钮打开原生对话框，MSAA 核对正文、优先级、截止名称。编辑提升已有任务到高优先级、保存旧清单的逾期任务、重启读回并清空截止，全部通过。
- `python tests/smoke/todo-storage.py` 退出 0，保持原待办 CLI JSON 字段与原始 SQLite 操作结果。
