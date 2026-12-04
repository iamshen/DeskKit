# 任务

- [x] 1.1 保存提示音设置，把实际投递接入日程和待办，完成 AOT、原生窗口和 Shell 收据验证。

## 验收证据

- Windows 11 企业版 22631，.NET SDK 11.0.100。解决方案构建无警告和错误，41 项测试通过，App 和 CLI 的 win-x64 Native AOT 发布退出码 0。
- `python -X utf8 -B tests/smoke/widget-reminder-sound.py` 从托盘打开原生设置，验证默认开启、保存后立即静音、重启读回、其他设置保留，以及两种原生静音弹窗和 Shell 接收回执。
- `python -X utf8 -B tests/smoke/calendar-reminders.py` 与 `python -X utf8 -B tests/smoke/todo-reminders.py` 复验默认配置的系统信息框、通知投递和重启去重。
- 本轮检查原生控件和 Shell 投递结果。音频输出未录制。
