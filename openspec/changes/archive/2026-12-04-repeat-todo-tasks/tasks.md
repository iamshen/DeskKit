# 任务

- [x] 1.1 交付原生重复设置、每日/工作日/每周实测、完成及恢复去重、旧数据兼容、Native AOT 和隔离窗口验收。

## 验收证据

- Win11 企业版 22631、.NET SDK 11.0.100；`dotnet build DeskKit.slnx --nologo` 无警告或错误，`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项。
- App 与 CLI 均通过 win-x64 Native AOT 发布。基于 `37220ce` 的 `DeskKit.exe` 为 5,571,072 字节。
- `powershell -NoProfile -ExecutionPolicy Bypass -File tests/smoke/todo-panel.ps1` 退出 0。真实面板以 MSAA 验证“重复”下拉框，设置工作日规则，确认下一次从周五跳到周一并保持高优先级。三次完成/恢复切换和应用重启后仅一条后续。
- `python tests/smoke/todo-storage.py` 退出 0。两个 Native AOT CLI 进程并发完成相同任务，验证每日/每周本地截止、跳过过去的周实例、重新完成不重复、旧 CLI 字段和其他表保持。
