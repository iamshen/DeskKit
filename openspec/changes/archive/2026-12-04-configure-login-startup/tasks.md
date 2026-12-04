- [x] 验证设置开关、路径含空格、注册与移除、保留无关项及取消。

Windows 11 22631、SDK 11.0.100，App win-x64 Native AOT 发布成功。python tests/smoke/calendar-settings.py 从发布版托盘打开设置中心，读到登录启动开关、勾选后取消并验证再次打开恢复原值。dotnet run --project tests/smoke/desktop-menu -c Release -- <DeskKit.exe> 的 RegLoadAppKeyW 私有蜂巢验证默认关闭、含空格中文路径的带引号 REG_SZ、当前安装识别、移除和其他安装/无关值保留。未更改实际用户启动项或执行注销登录。
