# 任务

- [x] 1.1 通过真实待办面板验证每月规则，验证月份边界和重启后的连续生成，完成 Native AOT 与测试。

## 验收证据

- Windows 11 企业版 22631，.NET SDK 11.0.100。`dotnet build DeskKit.slnx --nologo` 无警告或错误，`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项。App 与 CLI 均通过 win-x64 Native AOT 发布。
- `powershell -NoProfile -ExecutionPolicy Bypass -File tests/smoke/todo-panel.ps1` 退出 0。通过真实待办属性下拉框设置每月 31 日 11:17，完成后显示 2 月月底 11:17。重启后先编辑该实例的正文再完成，3 月继续生成在 31 日 11:17。
- `python -B tests/smoke/todo-storage.py` 保持 CLI、每日/每周和并发完成；`python -B tests/smoke/todo-reminders.py` 保持原生时钟、弹窗、Shell 通知、改期和重启去重。在 `309a435` 上完成两项回归，原生 DeskKit.exe 为 5,642,240 字节。
