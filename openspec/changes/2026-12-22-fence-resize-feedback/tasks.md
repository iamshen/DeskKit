## 1. 实现和验证
- [x] 1.1 统一 8 DIP 热区、八向缩放和原生方向指针。临时 .NET 11 几何探针直接读取实现，96/120/144/168/192 DPI、展开及折叠共 810 组坐标和光标 ID 全部通过。
- [x] 1.2 检查锁定、折叠和原生按钮行为，补齐现有交互冒烟入口。鼠标移动、捕获中光标及热区边界使用 `tests/smoke/fence-position.ps1 -Exe <发布程序> -CursorFeedback`，PowerShell 语法解析通过。实际窗口证据在 1.4。
- [x] 1.3 通过构建、测试和严格 OpenSpec 校验。
- [ ] 1.4 主控统一 Native AOT 发布和隔离沙盒冒烟，验证实际指针、标题按钮、分类和窗口几何。

## 完成记录

2026-12-22，基线 `d3cf7e5`，.NET 11.0.100。

- `dotnet build --no-restore --nologo -v:minimal` 退出 0，0 个警告、0 个错误。
- `dotnet test --no-build --nologo -v:minimal` 退出 0，Engine 1/1、Core 71/71。
- 临时几何探针输出 `resize_hit_and_cursor_cases=810; dpi=96,120,144,168,192`，退出 0。
- `openspec validate 2026-12-22-fence-resize-feedback --strict` 合法，`git diff --check` 通过。
- 未在主机运行交互冒烟，待主控从实际 AOT 构建统一沙盒复验。
