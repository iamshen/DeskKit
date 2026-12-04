## 1. 实现与验收

- [x] 1.1 常规设置与正常启动使用同一个冲突检测偏好。
- [x] 1.2 临时便携实测已识别进程下开关生效并恢复默认行为。
- [x] 1.3 Native AOT、数据基线和归档。

## 实测

- 以 7df5edd 为基线，.NET SDK 11.0.100，win-x64 Native AOT 发布退出 0，DeskKit.exe 为 7,032,832 字节。
- `python -X utf8 -B tests/smoke/conflict-detection-settings.py` 退出 0。正常零格子便携宿主使用合成 Coodesker 进程，默认启用，取消保留原设置，关闭后仍能启动，重新启用后同一进程触发冲突提示并以 10 退出，合成进程仍在运行。测试始终使用临时目录。
- Core 44 项、五页原生导航及 settings.json 示例 JSON 解析通过。
