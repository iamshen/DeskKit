- [x] 核实修改、单格覆盖、取消和恢复。

Windows 11 22631，win-x64 Native AOT。python -B -X utf8 tests/smoke/fence-opacity-settings.py 核对两扇真实格子窗口的合成像素；继承格从 100% 设为 0% 后像素变化，60% 覆盖格原像素不变。HWND 未销毁、更改重启后生效、取消保留原像素、清空恢复主题默认、未知布局字段仍在。
