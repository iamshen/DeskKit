# 验收

- [x] 1.1 严格校验与实现。
- [x] 1.2 Release 构建与测试。
- [x] 1.3 Native AOT 与隔离列表真实入口冒烟。

Windows x64，基线 ffe38fe，叠加标题栏候选。2026-12-22：
- `openspec validate 2026-12-22-preserve-fence-list-metadata --strict` 返回 0。
- `dotnet build DeskKit.slnx -c Release` 返回 0，0 警告、0 错误。
- `dotnet test DeskKit.slnx -c Release --no-build` 返回 0，Core 73/73、Engine 1/1。
- 使用 Python ast 解析新增 `tests/smoke/fence-list-metadata.py`，返回 0。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-preserve-fence-list-metadata --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- fence-list-metadata.py 和 fence-selection-label.py 返回 0。短、长文件名组首选中均保留日期时间，下一行元数据未改变。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
