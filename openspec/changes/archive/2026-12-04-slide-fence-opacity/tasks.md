- [x] 真实滑块键盘、数值同步及保存取消验证。

Windows 11 22631、win-x64 Native AOT。python -B -X utf8 tests/smoke/fence-opacity-settings.py 读取原生滑块 0/100 边界，输入 37.4 后读到滑块 37；右方向键实际生成通知，输入变为 38，保存布局为 0.38。已有取消、恢复默认、重启和原窗口像素回归通过。settings-navigation.py 通过。
