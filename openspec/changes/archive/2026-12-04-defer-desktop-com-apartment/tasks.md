## 1. 验收

- [x] 1.1 确认静置宿主的 COM 映像及普通入口和预览的共用途径。
- [x] 1.2 交替测量同样本的宿主与守护合计静置工作集和冷启动首帧。
- [x] 1.3 构建、AOT、严格规格校验，验证普通宿主、目录选择、硬件图标和刷新。

## 实测

Windows 11 x64 22631，96 DPI，.NET SDK 11.0.100，基线 `f7f828c`。`dotnet build` 0 警告和 0 错误，`dotnet test --no-build` 通过 41 项，App 和 CLI 的 `dotnet publish -c Release -r win-x64` 均退出 0。发布的 `DeskKit.exe` 为 5,527,552 字节，`DeskKit.Guard.exe` 为 7,168 字节。

PowerShell 7 交替运行[前案原始组合脚本](../2026-12-04-reduce-m2-resident-memory/measure-preview-and-guard.ps1)。同一映射格放 12 个文件，隔离宿主和独立守护握手后静置 5 秒，累加原始 `WorkingSet64` 字节。组合测试保留真实桌面文件、图标可见性和设置。

| 轮次 | 基线宿主 | 基线守护 | 基线合计 | 修改后宿主 | 修改后守护 | 修改后合计 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 16,936,960 | 3,584,000 | 20,520,960 | 16,232,448 | 3,579,904 | 19,812,352 |
| 2 | 17,014,784 | 3,584,000 | 20,598,784 | 16,257,024 | 3,584,000 | 19,841,024 |
| 3 | 16,822,272 | 3,579,904 | 20,402,176 | 16,109,568 | 3,579,904 | 19,689,472 |

三轮隔离组合均低于 20,000,000 字节。定位过程中发现 `combase.dll` 的宿主驻留由 999,424 降到 561,152 字节，`RPCRT4.dll` 由 524,288 降到 405,504 字节。完整 Explorer 图标接管场景的合计驻留仍待独立桌面实测。

`./measure-preview-start.ps1 -Exe <基线发布版>,<当前发布版> -Rounds 3` 在同一样本内交替启动新进程，计时至首个已提交且可见的格子 HWND。三轮由 161.5/123.9/120.4 ms 变为 145.3/121.8/121.0 ms，均在 500 ms 内。测量使用当前 Windows 磁盘缓存条件。

- `tests/smoke/ping.ps1` 和 `tests/smoke/single-instance.ps1` 使用真实发布包、临时便携配置与零格子布局。通过正常宿主挂载、Progman 底层读回、当前会话激活、正常退出、强杀后重启和当前用户 SID 管道验证。Explorer 图标窗口可见性 True→True，HideIcons 0→0。
- `tests/smoke/fence-mapping.ps1` 在 Native AOT 与 Debug 入口均通过真实目录选择、取消、导航、目录监听与解除映射。`tests/smoke/fence-render.ps1 -RequireHardware` 的四种样式均为 `hardware=True` 并捕获原生文件图标和文字像素。
- `tests/smoke/icon-watchdog.ps1` 验证释放退出 0、隔离宿主强杀退出 0、损坏快照退出 1 和错误创建时间不确认握手。`tests/smoke/fence-context-menu.ps1 -InspectOnly` 验证原生菜单、动态子菜单和键盘取消。`tests/smoke/note-windows.ps1` 验证两个原生便签恢复、WIC 原图像素、PNG/DIB 和预览。
- `python tests/smoke/fence-refresh.py --cold-rounds 2 --warm-rounds 3` 退出 0。文件名、删除和原生图标的像素采样上界分别为 184.5、190.0、199.9 ms。瞬时新增后删除合并为空帧，107.3 ms。
