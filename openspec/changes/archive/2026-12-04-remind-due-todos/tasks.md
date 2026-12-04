# 任务

- [x] 1.1 交付后台待办期限提醒和重启去重，完成构建、Native AOT、真实时钟、原生弹窗和 Shell 接收验证及日程提醒回归。

## 验收证据

- Windows 11 企业版 22631，.NET SDK 11.0.100。`dotnet build DeskKit.slnx --nologo` 退出 0，0 警告、0 错误；`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项。App 与 CLI 的 win-x64 Native AOT 发布均退出 0。
- `powershell -NoProfile -ExecutionPolicy Bypass -File tests/smoke/todo-panel.ps1` 退出 0。真实属性控件读取“到期提醒方式”，切换为弹窗后在进程重启及重复任务的下一次实例中验证保持。
- `python tests/smoke/todo-reminders.py` 退出 0。实际托盘定时器在面板关闭时补发离线提醒并捕获新到期任务，原生 Shell 接受两条合并提交，实际原生弹窗关闭后写回执。验证空启动未创建数据库，已完成、无期限与未来任务未提醒；原截止不重复，改期可再次提交。
- `python tests/smoke/calendar-reminders.py` 退出 0。此前发布的原生弹窗、Shell 提交、循环日程提前量、重启去重保持通过。Shell 接受由实际 `Shell_NotifyIconW` 返回值验证；通知中心是否显示由系统设置决定。
