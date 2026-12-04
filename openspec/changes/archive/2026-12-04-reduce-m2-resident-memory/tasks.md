## 1. 合计工作集

- [x] 1.1 用同一隔离组合测量正式 Native AOT 产物的基线，定位驻留映像。
- [x] 1.2 减少静置资源，复跑合计工作集与守护协议。
- [x] 1.3 构建、Native AOT 发布、严格规格校验和可见行为回归。
- [ ] M2 父案预算，宿主＋守护实际合计工作集低于 20,000,000 字节。

## 实测

Windows 11 x64 22631、96 DPI、.NET SDK 11.0.100。`dotnet build` 0 警告和 0 错误，`dotnet test --no-build` 通过 41 项，`dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0。

以 PowerShell 7 顺序运行同目录的 `./measure-preview-and-guard.ps1 -Exe <发布目录>/DeskKit.exe`。对照基线为 `9b84f16`。两个 AOT 包交替运行。原生托盘与映射文件夹共 12 个文件，守护握手后静置 5 秒，累加两进程的原始 `WorkingSet64` 字节。实验保留真实桌面图标设置、布局和文件。

| 轮次 | 基线宿主 | 基线守护 | 基线合计 | 修改后宿主 | 修改后守护 | 修改后合计 |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 18,821,120 | 3,903,488 | 22,724,608 | 16,941,056 | 3,584,000 | 20,525,056 |
| 2 | 18,882,560 | 3,899,392 | 22,781,952 | 16,760,832 | 3,579,904 | 20,340,736 |
| 3 | 18,976,768 | 3,899,392 | 22,876,160 | 16,732,160 | 3,584,000 | 20,316,160 |

三轮分别减少 2,199,552、2,441,216、2,560,000 字节，预算仍差 316,160–525,056 字节。进程映像归因显示托盘调用结束后 `Shell32.dll` 和 `windows.storage.dll` 不再在隔离宿主驻留。完整 Explorer 挂载和业务模块全开后的静置占用需另测。

- `tests/smoke/icon-watchdog.ps1` 通过。含空格与中文的缓存路径内，释放退出 0、杀死隔离宿主后的恢复入口退出 0、损坏快照退出 1、不同创建时间未确认握手。MSVC `dumpbin /loadconfig` 显示 `Security Cookie`、`CF instrumented` 和 `FID table present`。
- `tests/smoke/fence-render.ps1 -RequireHardware` 四种样式均以硬件目标输出真实文件夹图标与文字像素。`tests/smoke/fence-mapping.ps1` 验证系统选目录、取消、隐藏恢复、导航、目录监听和解除映射。
- `python tests/smoke/fence-refresh.py --cold-rounds 2 --warm-rounds 3` 退出 0。新增文件名实际提交最慢 128.6 ms，删除最慢 117.7 ms，名称和删除的像素采样上界分别 190.6 ms 和 174.7 ms。图标实际提交最慢 187.3 ms，像素采样上界 253.8 ms。瞬时新增后删除合并为空帧，109.2 ms。
- `tests/smoke/fence-context-menu.ps1 -InspectOnly` 验证真实 Shell 菜单、动态子菜单、键盘打开和取消。当前远程桌面下完整脚本在修改前后均未观测到临时文件的属性窗口。
