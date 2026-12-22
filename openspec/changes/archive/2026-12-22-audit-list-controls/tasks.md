## 1. 交付

- [x] 1.1 记录列表与范围控件规范及实拍
- [x] 1.2 检查原图、链接及缩放和高对比的适用范围。

## 主控集成与实拍

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.8 -p:FileVersion=1.0.2208.0 退出 0，应用 SHA256 为 91DE78AD9222421832E761089BA79C17BD575D4CE799B3F8DA1A8785FF7FCB65。
- 主控串行执行 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration。base 与 approved 两轮宿主、来宾退出均为 0，残留进程 0。最初的 before 写图失败，改为来宾本地截图后集中复制。probe 在保存后沿用已重建的格子旧句柄且截图移走鼠标，已重新取句柄并保持指针，复跑 drag 通过。正式对照采用 base 与 approved。
- 报告包含 25 组标准对照、18 组模拟对照、5 组高对比对照和 8 张交互图。逐一通过 Drawing.Image 加载。
- [实拍报告](../../../../docs/list-controls.html) 采用 Windows 11 沙盒 96 DPI 及系统高对比。125% 和 150% 是隔离副本字体与 DPI 模拟，未验物理高 DPI 与跨屏。
