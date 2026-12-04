## 1. 实现与验收

- [x] 1.1 保存自动归类设置和排除名单，保留其他字段。
- [x] 1.2 通过原生设置窗口验证分类即时刷新、重启读回与损坏文档保护。
- [x] 1.3 验证 win-x64 Native AOT 并归档。

## Windows 验收

- SDK 11.0.100；`dotnet build -c Release` 0 警告、0 错误；`dotnet run --project tests/DeskKit.Core.Tests -c Release` 退出 0。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0，实际生成 6,752,256 字节的原生 DeskKit.exe。
- `python tests/smoke/rules-policy.py` 退出 0。隔离目录的实际设置控件经保存后让原分类格刷新；排除后同一 HWND 不再可激活该文件；源文件、布局、自定义规则、未知 JSON 字段保持完整；取消、重启与损坏文档保护通过。
- `python tests/smoke/settings-navigation.py` 五页、MSAA、键盘、草稿和窗口销毁回归通过；`python tests/smoke/fence-organization.py` 自动和手动整理回归通过。
