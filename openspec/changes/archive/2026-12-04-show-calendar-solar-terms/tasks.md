- [x] 从 Native AOT 月历验证节气、相邻普通日期和农历显示选项。

天文台 1901–2100 年逐日文本表提取 4,800 个日期，每年 24 个、每月两个。核对 2026、2027 年 PDF 历表日号。Windows 11 22631，dotnet publish src/DeskKit.App -c Release -r win-x64 成功；python tests/smoke/calendar-holidays.py 遍历真实月历 730 天、断言 48 个节气名称与所有普通日期，休班配色回归通过。python tests/smoke/calendar-settings.py 核对寒露可随设置关闭，重启后仍隐藏。
