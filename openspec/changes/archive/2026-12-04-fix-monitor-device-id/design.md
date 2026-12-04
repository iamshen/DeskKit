## Context

格子布局以显示器设备名匹配快照。Native AOT 实测 `GetMonitorInfoW` 的单个设备名被产品调用截为一个反斜杠。

## Decisions

将 Win32 `MONITORINFOEXW.szDevice` 声明为 32 个固定 16 位码元，读取时按 UTF-16 字符串解释。用隔离测试程序以裸 Win32 缓冲区读回主屏设备名，与产品枚举比较。

## Risks / Trade-offs

本案修复设备名截断。拓扑重编号和显示器离线继续遵循布局回退规则。
