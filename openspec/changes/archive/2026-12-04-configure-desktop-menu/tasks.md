## 1. 实现与验收

- [x] 1.1 常规页和托盘共用右键菜单开关。
- [x] 1.2 原生设置和私有注册表蜂巢往返。
- [x] 1.3 Native AOT、回归与归档。

## 实测

- 重放至 fd8c262 后以 .NET SDK 11.0.100 发布真正的 win-x64 Native AOT，退出 0，DeskKit.exe 为 7,019,008 字节。
- `python -X utf8 -B tests/smoke/desktop-menu-settings.py` 退出 0。原生设置的取消、启用、关闭后持久化、重开读回、托盘停用及兄弟键保留均由 Windows 私有应用蜂巢证明，未写用户真实菜单注册。
- 既有 AOT `DesktopMenuSmoke.exe <DeskKit.exe>` 退出 0，八个动词、管道、未拥有的注册保护、既有单实例与正常宿主冷启动便签均通过。
- `python -B tests/smoke/settings-navigation.py` 通过五页导航回归。

- 最终重放至 d61544a 后同时保留全局折叠延迟与菜单控件。最终 AOT DeskKit.exe 为 7,022,592 字节，私有蜂巢和五页导航复验退出 0。
