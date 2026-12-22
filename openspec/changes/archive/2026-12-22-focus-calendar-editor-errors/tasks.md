## 1. 编辑器错误字段定位

- [x] 1.1 核对现有校验和原生字段，补错误提示与焦点定位。
- [x] 1.2 Release 构建通过。
- [x] 1.3 Native AOT 和隔离日历交互夹具复验，确认错误字段实际焦点、草稿保留、数据未写入及修正后保存。
- [x] 1.4 记录验收条件及差异，归档规格。

## 完成记录

- 2026-12-22，`openspec validate 2026-12-22-focus-calendar-editor-errors --strict` 退出 0，`dotnet build DeskKit.slnx -c Release --no-restore` 退出 0、0 警告、0 错误，`dotnet test tests/DeskKit.Core.Tests -c Release --no-build` 通过 73/73。`tests/smoke/calendar-keyboard-errors.py` AST 解析通过。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-focus-calendar-editor-errors --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- calendar-keyboard-errors.py 和 calendar-panel.py 均退出 0。标题、开始、结束、时间顺序、提前量错误均留在编辑器并聚焦相应字段。数据库无错误写入，修正后跨日保存及重启通过。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
