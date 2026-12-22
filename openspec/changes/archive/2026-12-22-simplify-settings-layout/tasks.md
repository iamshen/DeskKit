## 1. 简化设置中心导航与操作分组

- [x] 1.1 顶层直接显示内容，子页保留名称，保留导航的读屏名称。将偏好、子页、数据备份分组，并把退出与保存取消分开。
- [x] 1.2 发布后核对六页截图及 MSAA、Tab、草稿和关闭行为。

## 完成记录

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-simplify-settings-layout --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- settings-navigation.py 退出 0，六页明暗主题实拍，顶层页名不重复，两个子页保留标题，真实导航名称及控件矩形通过。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
