# 交付

提交消息：fix(fences): persist tab drags from fallback displays

Windows 11 22631 单屏、SDK 11.0.100。原生预览使用隔离目录和临时映射文件，可通过 tests/smoke/fence-tabs.ps1 -OfflineDisplay -Exe <DeskKit.exe> 复跑；移除 -OfflineDisplay 即为在线屏回归。两轮均输出 MERGE、SWITCH、CANCEL、DETACH。最终 DeskKit.exe 的 SHA-256 为 A80AA23035C6A2FC942C002A4D674ECAF611136850AF46773731747E4219F8A6。离线设备由布局快照模拟，原生窗口收到测试发送的鼠标消息，本案未操作实体显示器。
