## 1. 统一便签字号单位

- [x] 1.1 便签字号在设置中心和单张便签菜单统一显示 DIP，沿用原字号范围、存储值和缩放计算。
- [x] 1.2 通过原生窗口核对字号标签、菜单选中项、重开与正文行高。

## 完成记录

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-align-note-size-units --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- note-defaults.py、note-font-size.py 退出 0，12–20 DIP 行高 16–27 px，19 DIP 默认值、独立覆盖和重启读回正常。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
