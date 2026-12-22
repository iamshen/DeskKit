## 1. 交付

- [x] 1.1 统一列表框与下拉选项的行样式
- [x] 1.2 打开规则列表、便签列表、显示器和不同类型下拉，核对长文、首尾、选中与高对比。

## 主控集成与实拍

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.8 -p:FileVersion=1.0.2208.0 退出 0，应用 SHA256 为 91DE78AD9222421832E761089BA79C17BD575D4CE799B3F8DA1A8785FF7FCB65。
- 主控串行执行 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration。base 与 approved 两轮宿主、来宾退出均为 0，残留进程 0。最初的 before 写图失败，改为来宾本地截图后集中复制。probe 在保存后沿用已重建的格子旧句柄且截图移走鼠标，已重新取句柄并保持指针，复跑 drag 通过。正式对照采用 base 与 approved。
- 14 条分类规则与 14 项配色按 End 均到索引 13。实拍普通、窄、可编辑下拉、日程与待办重复选项、长便签、显示器选择，125% 和 150% 模拟确认行高 35、42。
- [实拍报告](../../../../docs/list-controls.html) 采用 Windows 11 沙盒 96 DPI 及系统高对比。125% 和 150% 是隔离副本字体与 DPI 模拟，未验物理高 DPI 与跨屏。
