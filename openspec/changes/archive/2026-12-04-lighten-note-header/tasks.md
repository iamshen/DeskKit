- [x] 减少纯色标题栏资源并对照测量。

Windows 11 22631、win-x64 Native AOT。对照 21ab071 和本案交替启动两轮。每次在新临时 portable 目录配置零格子，通过正常托盘命令 9 新建便签，取得 DeskKit.Note 窗口，等待 5 秒后由 GetProcessMemoryInfo 读取宿主 WorkingSetSize。对照为 25,489,408 / 25,489,408 B，本案为 23,973,888 / 24,006,656 B。该场景仅测单便签宿主。

dotnet publish src/DeskKit.App -c Release -r win-x64 通过。tests/smoke/note-windows.ps1 实测两张原生便签恢复、编辑、无障碍名称、PNG/DIB 粘贴和图片放大通过。使用隔离剪贴板。
