- [x] 验证四种规则、跨午夜、闰年及月历可见性。

Windows 11 22631，SDK 11.0.100。App、CLI 的 dotnet publish -c Release -r win-x64 均通过，dotnet test -c Release 41 项通过。python tests/smoke/calendar-events.py 验证每周跨午夜、月末跳月、闰日跳年、重叠多次和日程排序。python tests/smoke/calendar-panel.py 从实际发布版录入跨午夜周会，方向键前进七天读回生成实例，重启后复验通过。
