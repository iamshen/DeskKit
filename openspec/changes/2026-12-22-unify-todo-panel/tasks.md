## 1. 统一桌面待办面板样式

- [x] 1.1 从桌面入口复现并记录修复前截图。桌面打开空清单并添加一条待办，核对现有布局和命中区域。
- [x] 1.2 按 design.md 调整 TodoPanel.cs、TodoPanel.Desktop.cs、TodoRowRenderer.cs，补充针对两项场景的布局或窗口回归检查。
- [x] 1.3 运行 `dotnet build DeskKit.slnx -c Release`、`dotnet test tests/DeskKit.Core.Tests -c Release` 和 `dotnet publish src/DeskKit.App -c Release -r win-x64 -p:PublishAot=true`，确认通过。
- [ ] 1.4 用隔离数据从发布版桌面入口逐项复验。用长清单名、长标题和最窄支持宽度复测，检查按钮文字、输入法候选位置及折叠组不被遮挡。对照明暗主题、100% / 125% / 150% 缩放、默认及窄工作区截图，固定宽度窗口按实际支持尺寸验收。
- [ ] 1.5 复核截图、键盘操作、可访问名称与最终差异，记录命令、环境、退出码和未覆盖项，再同步规格并归档。

## 完成记录

- 2026-12-22，基线 23e46b3。[修复前](evidence/before-todo.png) / [浅色](evidence/light-todo.png) / [深色](evidence/dark-todo.png)。
- Release 构建 --no-restore 为 0 警告 0 错误，Core.Tests --no-build 通过 71/71，win-x64 Native AOT publish --no-restore 退出 0。DeskKit.exe SHA256 为 9E0F2D56A0111E5A9DDF3D190788C5032C1D719DF48CFA864CFAE91372663431。
- pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration artifacts/ui1222/run.wsb -TimeoutSeconds 180 退出 0，round6 来宾 PASS，宿主两个沙盒进程均为零。隔离便携数据，从托盘打开窗口，实际屏幕像素见 evidence。todo-desktop-layout.py 退出 0。340/260/180 宽度的控件无重叠，左右 12 DIP，筛选与按钮同高，MSAA 名称、长清单、长正文和完成组展开通过。未单独验证输入法候选窗位置。
- 沙盒仅支持 96 DPI，缩放范围返回 [0,0,0]。125% 和 150% 未实测，保留 1.4、1.5 待补验归档。

### 12 月 22 日待办字体复验

- [x] [浅色](evidence/type-light-todo.png)、[深色](evidence/type-dark-todo.png)、[窄窗口](evidence/type-light-narrow.png)复核标题、正文和辅助文字层次。round7 的空格操作未明确选中行，round8 先选中再按空格，todo-desktop-layout.py 检查 340、260、180 宽度与完成组交互通过。未证明首轮偶发失败的唯一原因。
- round8，96 DPI，scripts/run-sandbox.ps1 -Configuration artifacts/ui1222/cal8.wsb 退出 0，来宾 PASS，两个沙盒进程归零。整合窗口图标基线后 Release 构建 0 警告、0 错误，Core.Tests 71/71，win-x64 Native AOT 发布退出 0。
- WPS 桌面助手 12.1.0.26373 登录后实查桌面菜单、周历、日程视图及设置，未找到独立待办页。只参考可见的文字层级，保留 DeskKit 的原生筛选、编辑与移动功能。高 DPI 与输入法候选窗仍未实测。
