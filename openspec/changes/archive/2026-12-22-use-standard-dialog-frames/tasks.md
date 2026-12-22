## 1. 交付

- [x] 1.1 为有标题窗口恢复标准系统框架
- [x] 1.2 打开设置、提醒、编辑器、便签列表、各短表单与独立预览，验证原生关闭命中和标题图标。

## 验收记录

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.1 -p:FileVersion=1.0.2201.0 退出 0。
- pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 分别运行 before.wsb 和 after.wsb。两轮启动器、来宾退出码均为 0，残留沙盒进程均为 0。
- 前后 36 组标题状态的 WS_EX_TOOLWINDOW 数量由 36 降至 0。修复后大小图标均非零，WM_NCHITTEST 均返回 20。设置系统关闭命令记录 closed True。
- [实拍报告](../../../../docs/window-frames.html) 使用 Windows 11 浅色 96 DPI。未复验真实高 DPI、高对比和禁用阴影环境。
