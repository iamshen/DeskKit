# 验收

- [x] 1.1 严格校验与实现。
- [x] 1.2 Release 构建与测试。
- [x] 1.3 Native AOT 与隔离分类选择真实入口冒烟。

Windows x64，基线 ffe38fe，叠加标题栏及列表候选。2026-12-22：
- `openspec validate 2026-12-22-adapt-narrow-fence-categories --strict` 返回 0。
- `dotnet build DeskKit.slnx -c Release` 返回 0，0 警告、0 错误。
- `dotnet test DeskKit.slnx -c Release --no-build` 返回 0，Core 73/73、Engine 1/1。
- 使用 Python ast 解析 `tests/smoke/fence-category-narrow.py` 返回 0。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-adapt-narrow-fence-categories --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- fence-category-narrow.py、fence-filter-actions.py、fence-category-spacing.py 均返回 0。92、140 DIP 完整菜单、焦点、方向键、Esc 和 MSAA 名称通过。140 DIP 拉宽后的新窗口仍选中文件夹。280、360 DIP 实测分类栏字形上下留白 8/7 px。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
