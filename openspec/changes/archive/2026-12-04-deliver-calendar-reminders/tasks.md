- [x] 关闭月历时验证到点弹窗、Shell 通知提交以及重启去重。

Windows 11 22631、SDK 11.0.100，App 与 CLI 原生 AOT 发布成功。python tests/smoke/calendar-reminders.py 在隔离数据库加入一天前的每日会议和单次会议，均提前一分钟提醒。关闭月历，真实 WM_TIMER 在到点后触发，捕获弹窗并点击确定。Shell 接受另一个实例的通知提交，两个实例的回执时间准确，重启后经过下一轮定时器仍无重复弹窗。未实测 Windows 通知横幅能否在当前系统通知设置下展示。
