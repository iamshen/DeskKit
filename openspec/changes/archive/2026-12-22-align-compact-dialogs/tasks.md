## 1. 交付

- [x] 1.1 对齐原生短表单
- [x] 1.2 核对同一 DPI 下的十个入口，检查下拉框、百分比和末行按钮。

## 验收

`dotnet build DeskKit.slnx -c Release` 退出 0，0 警告、0 错误。`dotnet publish src/DeskKit.App -c Release -r win-x64` 公测参数 Native AOT 成功。主控通过 `pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration artifacts/dialogs-1222/after.wsb` 运行，启动器与来宾均为 0，残留进程 0。Windows 沙盒浅色、96 DPI，未验多屏及高 DPI。实拍见 docs/dialog-audit.html。

原生窗口实拍核对 10 个入口。格子、便签、清单、月历、三种显示器选择按 46×16 DLU 布置按钮。格子百分比与恢复全局无碰撞，三类显示器列表下缘距按钮约 16 px，系统下拉框收起时不挡移动按钮。
