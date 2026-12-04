# 交付记录

系统时间保持原值，以真实 HWND 接收 WM_TIMECHANGE 和午夜定时消息验收。

Windows 11 22631：f5b3f6e 收到 WM_TIMECHANGE 后仍保留模拟的旧按钮名称（退出 1）。候选在隔离预览及正常便携宿主均退出 0。正常入口把校时消息发给托盘，再在已嵌入月历读回今日与选中日期名称。未设置纪念日时，注入午夜定时消息后近期列表新增一个实际 CLI 写入的日程。测试未改变系统时间，未等待真实午夜。

dotnet publish src/DeskKit.App 和 DeskKit.Cli -c Release -r win-x64 均通过。calendar-milestone.py 通过，dotnet test DeskKit.slnx -c Release 共 49 项通过。
