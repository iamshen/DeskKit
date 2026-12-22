## 1. 今日标记透明背景对比

- [x] 1.1 核对蓝色壁纸实际像素和选择状态，确认圆环透明合成对比度问题。
- [x] 1.2 在桌面绘制中复用正文色和边框宽度，更新 PRD 与视觉令牌，保持日期布局。
- [x] 1.3 Release 构建和 Core.Tests 通过。
- [x] 1.4 Native AOT 发布通过，用实际日历入口复验今日选中与未选中时的圆环双色像素。
- [x] 1.5 记录实拍、明暗主题、字体对比和高 DPI 覆盖情况，复核差异并同步规格归档。

## 完成记录

- 2026-12-22 主控实拍基线截图，96 DPI，蓝壁纸。用 System.Drawing.Bitmap 读取今日环位置与邻接像素，具体坐标及值见 design.md。
- `openspec validate 2026-12-22-distinguish-calendar-today --strict` 退出 0；`dotnet build DeskKit.slnx -c Release --no-restore` 退出 0，0 警告、0 错误；`dotnet test tests/DeskKit.Core.Tests -c Release --no-build` 退出 0，73/73。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-distinguish-calendar-today --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- calendar-desktop-style.py 返回 0。选中和未选中蓝色像素 32/24，外圈均为 14。检查蓝色壁纸下实拍和 308×286 周视图、526 高月视图。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
