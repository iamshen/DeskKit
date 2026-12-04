- [x] 实测方角、圆角、覆盖和恢复。

Windows 11 22631，win-x64 Native AOT。python -B -X utf8 tests/smoke/fence-opacity-settings.py 对比同一 HWND 相同 24×24 原生角部像素区域，0、8、20 DIP 三组各异，独立覆盖为 8 DIP 的另一格子保持原像素。取消和重启后像素比对均通过。
