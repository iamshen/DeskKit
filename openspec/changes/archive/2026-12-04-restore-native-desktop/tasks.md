## 1. 实现与验收

- [x] 1.1 常规页使用现有正常宿主退出与图标恢复。
- [x] 1.2 正式零格子临时便携宿主正常退出与状态保留。
- [x] 1.3 Native AOT、回归和归档。

## 实测

- 重放至 dd7589c 后 Native AOT 发布退出 0，DeskKit.exe 为 7,024,128 字节。
- `python -X utf8 -B tests/smoke/restore-native-desktop.py` 退出 0。通过正式临时便携宿主点击恢复按钮，设置与托盘窗口销毁、进程退出 0；布局、规则、设置文件和原生图标偏好均逐项对照保留。
- 用零格子夹具避免对实际桌面图标临时接管。按钮与既有托盘退出共用宿主退出入口，恢复守护异常退出行为沿用 M1 验收。
- `python -B tests/smoke/settings-navigation.py` 退出 0。
