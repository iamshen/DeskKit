## 1. 区分快捷搜索空状态和焦点

- [x] 1.1 保留单行空查询，在无记录的最近分组显示明确提示，按主题绘制可读输入提示，结果焦点独立于选中底色。
- [x] 1.2 在发布版检查明暗截图、键盘分组、空历史、无匹配与恢复输入。

## 完成记录

### 集成复验

Windows x64，.NET 11.0.100。以本案严格校验、Release 构建和测试、应用 Native AOT 发布为基线。

- `openspec validate 2026-12-22-clarify-search-states --strict`、`dotnet build DeskKit.slnx -c Release`、`dotnet test DeskKit.slnx -c Release --no-build`、`dotnet publish src/DeskKit.App -c Release -r win-x64` 均退出 0。构建 0 警告，Core 73/73，Engine 1/1。
- quick-search.py 默认与 --recent 两轮退出 0。核对 640×48 空输入、空历史、无匹配、分组与 Esc 关闭，明暗提示实拍及输入名称。结果焦点轮廓按 ODS_FOCUS 绘制，未单独测屏幕阅读器语音。
- 通过 scripts/run-sandbox.ps1 串行验收，使用隔离数据。截图为 96 DPI。来宾缩放范围仅 100%，未验证 125%、150% 和实际跨屏。
