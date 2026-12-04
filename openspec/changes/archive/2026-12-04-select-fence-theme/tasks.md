- [x] 设置保存后验证原窗口像素、单格覆盖、取消及恢复。

Windows 11 22631，win-x64 Native AOT。python -B -X utf8 tests/smoke/fence-opacity-settings.py 用两个实际格子 HWND 验证浅色到深色的全局像素变化及独立深色覆盖不变，再切回浅色和跟随系统，确认取消、重启、透明度及未知布局字段。settings-navigation.py 核对原生主题选择、五页导航、焦点与窗口销毁。
