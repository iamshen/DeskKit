## 1. 手动重建本地索引

- [x] 1.1 接通原生按钮、后台全量重建、状态和原子替换。
- [x] 1.2 实测修复损坏缓存、读回配置根及失败时旧缓存保留。

## 完成记录

- 在 `ac73e87` 基线上，`dotnet build src/DeskKit.App` 0 个警告、0 个错误，`dotnet test` 41 项通过，OpenSpec 严格校验 64 项通过。`dotnet publish src/DeskKit.App -c Release -r win-x64` 完成原生代码生成，DeskKit.exe 为 6,550,528 字节。
- `python -B tests/smoke/index-rebuild.py` 通过。在隔离设置窗口从损坏缓存重建，核对 SQLite 完整性与 FTS 结果；模拟占用缓存后分别取消、等待失败、解除占用重试。旧文件字节和设置未被非成功操作改写，临时库清除后搜索面板读到新文件。
- Everything 偏好和本地索引范围的设置窗口冒烟同轮复验通过。
