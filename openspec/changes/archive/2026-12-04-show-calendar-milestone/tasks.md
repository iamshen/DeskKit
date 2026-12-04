# 任务

- [x] 1.1 交付真实月历入口、倒数及年度纪念日计算、清除、重启和 Native AOT 验收。

## 验收证据

- Windows 11 企业版 22631、.NET SDK 11.0.100。解决方案零构建警告及错误，47 项测试通过，覆盖到期过去和闰日。App 与 CLI 的 win-x64 Native AOT 发布成功。
- `python -X utf8 -B tests/smoke/calendar-milestone.py` 验证真实托盘及月历、非法日期、倒数、按年重复、取消、重启、清除与现有日程共存。通过窗口计时器消息复验午夜刷新路径，保留系统时钟原值。
- `python -X utf8 -B tests/smoke/calendar-upcoming.py` 与 `python -X utf8 -B tests/smoke/calendar-panel.py` 复验折叠尺寸、Tab 顺序、日程和待办、42 个日期按钮、今日高亮和日程保存。
