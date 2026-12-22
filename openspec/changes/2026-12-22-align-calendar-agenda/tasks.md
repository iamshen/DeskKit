## 1. 调整桌面日历与当日日程间距

- [x] 1.1 从桌面入口复现并记录修复前截图。周视图选中无日程的今天并显示农历，核对现有布局和命中区域。
- [x] 1.2 按 design.md 调整 CalendarPanel.Desktop.cs、CalendarDesktopRenderer.cs，补充针对两项场景的布局或窗口回归检查。
- [x] 1.3 运行 `dotnet build DeskKit.slnx -c Release`、`dotnet test tests/DeskKit.Core.Tests -c Release` 和 `dotnet publish src/DeskKit.App -c Release -r win-x64 -p:PublishAot=true`，确认通过。
- [ ] 1.4 用隔离数据从发布版桌面入口逐项复验。复测跨月六行、节假日角标、日程视图和近期展开收起，核对底部快捷按钮与窗口底边。对照明暗主题、100% / 125% / 150% 缩放、默认及窄工作区截图，固定宽度窗口按实际支持尺寸验收。
- [ ] 1.5 复核截图、键盘操作、可访问名称与最终差异，记录命令、环境、退出码和未覆盖项，再同步规格并归档。

## 完成记录

- 2026-12-22，基线 23e46b3。[修复前](evidence/before-calendar.png) / [浅色](evidence/light-calendar.png) / [深色](evidence/dark-calendar.png)。
- Release 构建 --no-restore 为 0 警告 0 错误，Core.Tests --no-build 通过 71/71，win-x64 Native AOT publish --no-restore 退出 0。DeskKit.exe SHA256 为 9E0F2D56A0111E5A9DDF3D190788C5032C1D719DF48CFA864CFAE91372663431。
- pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration artifacts/ui1222/run.wsb -TimeoutSeconds 180 退出 0，round6 来宾 PASS，宿主两个沙盒进程均为零。隔离便携数据，从托盘打开窗口，实际屏幕像素见 evidence。calendar-desktop-style.py 退出 0。周视图空日由 308×384 缩至 308×274，单条高 289，月空日高 454。检查 4/6 DIP 间隔、同排中线、24 条末项可达、删空收缩、六行跨月和近期展开。
- 沙盒仅支持 96 DPI，缩放范围返回 [0,0,0]。125% 和 150% 未实测，保留 1.4、1.5 待补验归档。

### 12 月 22 日日期与节气复验

- [x] 复核选中今日同时显示冬至时的上下留白。36 DIP 原布局中两行相接，现采用 48 DIP 行高、6 DIP 行间留白和 14 DIP 半粗体日期。保留 [原图](evidence/light-calendar.png)、[修正后周视图](evidence/spacing-light-calendar.png)及[月视图](evidence/spacing-light-view1.png)。
- round8，96 DPI，Release 0 警告、0 错误，Core.Tests 71/71，Native AOT 成功。scripts/run-sandbox.ps1 -Configuration artifacts/ui1222/cal8.wsb 退出 0，来宾 PASS，双进程归零。calendar-desktop-style.py 验证日期格高、星期及日程间隔、空日与溢出行，周 308×286、月 308×526。高 DPI 缺口仍保留。
