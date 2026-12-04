# 任务

- [x] 1.1 交付真窗口中默认折叠的近期日程/待办预览、键盘操作和 SQLite 查询，完成 AOT、测试及隔离原生冒烟。

## 验收证据

- Win11 企业版 22631，.NET SDK 11.0.100。`dotnet build DeskKit.slnx --nologo` 无警告或错误，`dotnet test DeskKit.slnx --no-build --nologo` 通过 41 项。App/CLI 的 win-x64 Native AOT 发布退出 0。
- `python -X utf8 -B tests/smoke/calendar-upcoming.py` 在隔离数据库启动真实月历。读取初始折叠与展开、收起后的窗口高度，验证三条按时间混排的日程/待办（含周重复实例）、已完成任务与远期事件过滤。切到另一天保留近期预览，原生日程列表随日期更新，并逐项读回 Tab 导航焦点。
- `python -X utf8 -B tests/smoke/calendar-panel.py` 通过原有日期网格、农历、原生新建日程、取消、校验、跨午夜及重复日程回归。
