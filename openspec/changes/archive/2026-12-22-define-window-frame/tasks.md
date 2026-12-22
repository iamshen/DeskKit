## 1. 交付

- [x] 1.1 统一窗口框架规范与导航选中态
- [x] 1.2 检查六个设置页面，核对当前项、子页归属和键盘焦点绘制。

## 验收记录

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.1 -p:FileVersion=1.0.2201.0 退出 0。
- pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 分别运行 before.wsb 和 after.wsb。两轮启动器、来宾退出码均为 0，残留沙盒进程均为 0。
- 设置四个分类和两个子页实拍见报告第 1 至 7 组，选中项使用整行底色且无左侧色条。源码复核 DrawFocusRect 仍按原生焦点状态独立绘制。
- [实拍报告](../../../../docs/window-frames.html) 使用 Windows 11 浅色 96 DPI。未复验真实高 DPI、高对比和禁用阴影环境。
