# 验收

- [x] 1.1 严格校验及实现格子标题和焦点工具共享布局。
- [x] 1.2 Release 构建与测试。
- [x] 1.3 Native AOT 及隔离 Windows Sandbox 原生标题工具冒烟，默认和窄窗；记录主题、DPI 与运行结果。

Windows x64，基线 ffe38fe。2026-12-22：
- `openspec validate 2026-12-22-align-fence-ui --strict` 返回 0，提案有效。
- `dotnet build DeskKit.slnx -c Release` 返回 0，0 警告、0 错误。
- `dotnet test DeskKit.slnx -c Release --no-build` 返回 0，Core 73/73、Engine 1/1。
- `python -B -c "import ast,pathlib; ast.parse(pathlib.Path('tests/smoke/fence-header-actions.py').read_text(encoding='utf-8'))"` 返回 0。
- 源码确认最小拖拽宽度为 92 DIP，普通格四个按钮各 12 DIP、标题 24 DIP；映射格五个按钮各 12 DIP、标题 12 DIP。140 DIP 映射格五个按钮各 17.6 DIP、标题 32 DIP。320 DIP 时恢复五个 24 DIP 按钮、标题 180 DIP。计算结果仅作几何核对。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-align-fence-ui --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- fence-header-actions.py 320 与 140 DIP 预览、--mounted --width 140 返回 0。140 DIP 标题宽 32 px，预览核对整组键盘显现与焦点，挂载核对实际菜单与折叠恢复。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
