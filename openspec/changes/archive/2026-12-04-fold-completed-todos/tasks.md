# 任务

- [x] 1.1 配置完成项自动折叠并保留展开、筛选和恢复入口，完成 Native AOT 和隔离原生窗口验收。

## 验收证据

- Windows 11 企业版 22631、.NET SDK 11.0.100。`dotnet build DeskKit.slnx --nologo` 无警告、无错误，`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项；App 和 CLI 的 win-x64 Native AOT 发布成功。
- `powershell -NoProfile -ExecutionPolicy Bypass -File tests/smoke/todo-panel.ps1` 在隔离配置通过原生托盘打开设置，验证旧配置默认沉底、设置保存后向已打开面板立即生效、原生完成组按钮可访问名称与数量、展开/收起、完成筛选独立、恢复和重启读回。
- `python -X utf8 -B tests/smoke/quick-search.py` 通过真 Alt+X 注册及搜索，配置为折叠时从结果打开完成任务，选中并显示该任务。
