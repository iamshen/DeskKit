- [x] Win11 22631，原生 App/CLI、临时待办数据库。外部 SQLite BEGIN EXCLUSIVE 后给真实托盘窗口发送提醒 timer 消息，120 ms 后发 WM_NULL，SendMessageTimeoutW 在 1208 ms 返回超时；释放事务后可退出。
- [x] 修改提醒轮询并验证锁定期间的托盘响应及退出。
- [x] 验证无锁后的真实日程、待办投递及去重，完成 Release、真实 Native AOT 和 OpenSpec 校验。

Release win-x64 App/CLI Native AOT 发布退出 0。todo-reminders.py 用临时数据库验证独占锁期间 1 秒时限的托盘响应、保持锁时退出、另一轮释放锁后按期投递两条待办并去重，以及真实原生弹窗。calendar-reminders.py 验证关闭月历后日程按提前量提醒、真实弹窗、Shell 通知和跨重启回执，退出 0。

- [x] f6e241a 的普通便携入口、临时零格子资料。remount-reminders.py 在 SQLite 独占事务内触发旧托盘的提醒计时器，随后经托盘重启命令重建宿主。旧托盘在释放事务之前销毁，同一进程的新托盘送达已提交的到期提醒；点击真实弹窗按钮后读到一条匹配任务和到期时间的回执，再次触发计时器未显示重复弹窗。测试通过托盘正常退出。此处重建由托盘命令触发。
