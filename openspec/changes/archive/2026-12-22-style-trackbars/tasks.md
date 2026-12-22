## 1. 实施

- [x] 1.1 核对全部自有原生滑块入口，完成公共绘制及接入。
- [x] 1.2 编译相关产品项目，检查构建结果。工作树 H:\worktrees\DeskKit-tracks 中运行 dotnet build src/DeskKit.App/DeskKit.App.csproj -c Release --nologo，退出码 0，0 警告、0 错误。公共分类接入及最终 AOT、运行和实拍由主控集成核验。

## 2. 验收

- [x] 2.1 从全局及单格两处实际入口检查静置、悬停、按下、焦点、禁用，以及鼠标和键盘 0、50、100 百分数联动、恢复和保存取消。
- [x] 2.2 实拍默认 DPI、缩放与高对比。记录覆盖情况及未验证项。

## 主控集成与实拍

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.8 -p:FileVersion=1.0.2208.0 退出 0，应用 SHA256 为 91DE78AD9222421832E761089BA79C17BD575D4CE799B3F8DA1A8785FF7FCB65。
- 主控串行执行 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration。base 与 approved 两轮宿主、来宾退出均为 0，残留进程 0。最初的 before 写图失败，改为来宾本地截图后集中复制。probe 在保存后沿用已重建的格子旧句柄且截图移走鼠标，已重新取句柄并保持指针，复跑 drag 通过。正式对照采用 base 与 approved。
- 全局、单格 Home/End 为 0/100，设置 56 后数字跟随。单格保存 50 后重开 50，调至 100 取消后仍 50，恢复全局后 19。实际鼠标从 0 拖到中间，两处读数分别 50 和 51，悬停、按下和禁用状态见报告。
- [实拍报告](../../../../docs/list-controls.html) 采用 Windows 11 沙盒 96 DPI 及系统高对比。125% 和 150% 是隔离副本字体与 DPI 模拟，未验物理高 DPI 与跨屏。
