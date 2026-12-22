## 1. 恢复列表焦点绘制

- [x] 1.1 核对合成绘制、原生列表焦点与选择，按设计传递焦点状态。
- [x] 1.2 Release 构建通过。
- [x] 1.3 Native AOT 和隔离日历交互夹具复验，确认实际键盘焦点、选择及日程列表像素。
- [x] 1.4 记录明暗主题、DPI 等验收条件，复核差异并归档。

## 完成记录

- 2026-12-22，`openspec validate 2026-12-22-show-calendar-list-focus --strict` 退出 0，`dotnet build DeskKit.slnx -c Release --no-restore` 退出 0、0 警告、0 错误，`dotnet test tests/DeskKit.Core.Tests -c Release --no-build` 通过 73/73。`tests/smoke/calendar-keyboard-errors.py` AST 解析通过。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-show-calendar-list-focus --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- 与编辑器案共用 calendar-keyboard-errors.py，退出 0。空列表焦点前、聚焦、离开右沿像素为 0/124/0，两个非空列表均为 0/18/0。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
