- [x] 核对两年全部通知日期并验证发布版月历的文字、色值和无标记日期。

Windows 11 22631、SDK 11.0.100。win-x64 Native AOT 发布通过。python tests/smoke/calendar-holidays.py 遍历真实月历 730 天，核对 62 个放假日期、11 个补班日期以及普通日期。PrintWindow 在 2026 年 10 月 1 日、10 月 10 日分别检测到绿色像素 60 个、红色像素 85 个。python tests/smoke/calendar-panel.py 既有日程与键盘交互回归通过。
