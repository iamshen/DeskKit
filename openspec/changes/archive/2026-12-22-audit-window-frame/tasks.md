## 1. 交付

- [x] 1.1 记录窗口框架实拍对照
- [x] 1.2 核对报告前后截图、范围与实际系统状态。

## 验收记录

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.1 -p:FileVersion=1.0.2201.0 退出 0。
- pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 分别运行 before.wsb 和 after.wsb。两轮启动器、来宾退出码均为 0，残留沙盒进程均为 0。
- 两份报告各核对 58 个 article，使用 System.Drawing.Image.FromFile 逐张解码 116 个路径并检查目录锚点，均成功。覆盖 36 个有框状态、11 个系统窗口和 11 个无框组件或菜单状态。
- [实拍报告](../../../../docs/window-frames.html) 使用 Windows 11 浅色 96 DPI。未复验真实高 DPI、高对比和禁用阴影环境。
