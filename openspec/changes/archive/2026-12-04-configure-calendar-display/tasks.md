- [x] 验证托盘、桌面菜单分派、两个选项的独立持久化、打开的月历刷新与窗口销毁。

Windows 11 22631、SDK 11.0.100。App win-x64 Native AOT 发布成功。dotnet test -c Release 通过 41 项。python tests/smoke/calendar-settings.py 验证从托盘打开、取消和保存、已打开月历立即刷新、对话框销毁、其他配置字段保留及进程重启后读回。desktop-menu 隔离应用蜂巢和真实发布 EXE 通过 7 个动词的注册与命令转交，未修改用户注册表。
