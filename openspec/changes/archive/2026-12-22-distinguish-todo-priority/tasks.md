## 1. 优先级状态的视觉区分

- [x] 1.1 核对现有绘制和 DESIGN.md，实现优先级形状并保留名称、正文起点和完成态。
- [x] 1.2 Release 构建和 Core.Tests 通过。
- [x] 1.3 Native AOT 发布通过，隔离桌面入口实际验证原生列表的普通、中、高优先级形状、名称及完成态。
- [x] 1.4 记录明暗主题、窄窗口及高 DPI 验收情况，复核差异并同步规格归档。

## 完成记录

- 2026-12-22，Windows 主机，`openspec validate 2026-12-22-distinguish-todo-priority --strict` 退出 0；`dotnet build DeskKit.slnx -c Release` 退出 0，0 警告、0 错误；`dotnet test tests/DeskKit.Core.Tests -c Release --no-build` 退出 0，73/73。
- `tests/smoke/todo-desktop-layout.py` Python AST 解析成功。扩充夹具经编辑待办的正常入口逐一设置普通、中、高优先级，读取原生列表行文本及实际 PrintWindow 像素。待在集成 AOT 载荷上运行窗口验证。

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-distinguish-todo-priority --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- todo-desktop-layout.py 退出 0，实测普通、中、高标记数分别为 0、1、2。180、260、340 宽度、长名称、折叠组和原生读屏标签通过。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
