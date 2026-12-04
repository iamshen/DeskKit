- [x] 新增和跨进程查询日程，验证月界、提醒与非法区间。

Windows 11 22631、SDK 11.0.100。dotnet test -c Release 通过 41/41。dotnet publish src/DeskKit.Cli 与 src/DeskKit.App -c Release -r win-x64 均生成原生 EXE，退出 0。python tests/smoke/calendar-events.py 退出 0，独立进程读回跨年会议的对话框、提前 30 分钟、重复规则与颜色，查询排除恰好碰到前后边界的事件。该实测覆盖存储与范围查询，月历窗口和提醒投递另案验收。
