## 1. 图标接管与恢复

- [x] 1.1 持久快照、守护握手及所有权核对。原生守护握手并监视宿主，双杀留下快照供重启补偿。
- [x] 1.2 在 App 启动和退出生命周期接入，验证构建、测试和原生发布。构建、8 项测试、win-x64 AOT 发布全部退出 0。
- [x] 1.3 在 Windows 交互桌面验证正常退出、强杀、重复恢复、快速重启和用户原先已隐藏的情况。便携原生产品冒烟退出 0，初始偏好及实际可见性均已恢复。

## 完成记录

2026-12-04，交互式 Windows 11 企业版 x64，内部版本 22631，SDK 11.0.100。基线 `f24e675`。

- `openspec validate 2026-12-04-recover-desktop-icons --strict`：有效，退出 0。
- `dotnet build`：0 个警告、0 个错误，退出 0。`dotnet test --no-build`：Core 7 项、Engine 1 项通过，退出 0。
- `dotnet publish src/DeskKit.App -c Release -r win-x64`：`Generating native code`，退出 0；`DeskKit.exe` 为 3375104 字节。
- `./tests/smoke/recovery.ps1`：`early_close_exit=0; restored=True`、`tray_restart=1; active_watchdogs=1`、`tray_restart=2; active_watchdogs=1`、`graceful_exit=0; restored=True`、`forced_exit=-1; restored=True`、`rapid_restart_restored=True`、`startup_compensation_restored=True; repeated_restore=True`、`initially_hidden_preserved=True`、`original_hidden=False; original_restored=True`。
- `mount.ps1` 实测 Progman 挂载，关闭退出 0，空桌面退出 3。`conflicts.ps1` 的 9 个检查均通过，命中冲突时退出 10，图标状态保持 `True/0`。`tray.ps1` 重启与退出成功，托盘图标已移除。
- 冒烟采样的进程工作集：宿主 13471744 字节、守护 9867264 字节，合计 23339008 字节。Private Bytes 合计 8577024 字节。记录为 M1 当前功能的即时采样。
- 本轮实机覆盖 22631，其他 Windows 版本未实测。
