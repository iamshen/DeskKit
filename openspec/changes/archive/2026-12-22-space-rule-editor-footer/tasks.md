## 1. 分隔规则编辑器的目录选项与操作按钮

- [x] 1.1 沿用原生对话框的组间留白，将确定和取消按钮整体下移，维持两侧对齐与完整的底部边距。
- [x] 1.2 沙盒测量实际原生矩形并复验规则增删改、拖动和取消。

## 完成记录

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-space-rule-editor-footer --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- rules-editor.py 退出 0，新建与编辑均测得间距 10 px，鼠标拖动、键盘、分类、保存及取消通过。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
