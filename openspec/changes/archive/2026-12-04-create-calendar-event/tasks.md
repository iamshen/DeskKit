- [x] 双击与键盘新建，覆盖保存、取消、校验和重启恢复。

Windows 11 22631、SDK 11.0.100。App 与 CLI 分别通过 win-x64 Native AOT 发布，dotnet test -c Release 通过 41 项。python tests/smoke/calendar-panel.py 通过：真实窗口消息触发双击和 Enter、取消、空标题和逆序起止校验，录入跨午夜会议并确认同日及次日列表显示，重启后仍可见。隔离 SQLite 查询读回 dialog、30、weekly、meeting，未产生取消的记录。提醒投递及重复实例展开另行验证。
