- [x] 实测图标重绘、单格覆盖、取消及恢复。

Windows 11 22631，win-x64 Native AOT；python -B -X utf8 tests/smoke/fence-opacity-settings.py 检查真实 Shell 文件夹图标四档像素区域各异，同一 HWND 立即刷新。另一窗口覆盖 24 DIP 后像素保持一致；取消、保存、重启后再次比对图标区域均通过。settings-navigation.py 验证原生控件与五页导航。
