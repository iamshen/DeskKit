## 1. 本地文件搜索

- [x] 1.1 实现可配置的本地文件增量 FTS5 缓存与取消。
- [x] 1.2 接通正常面板、分组及系统路径动作。
- [x] 1.3 由真实 Native AOT 产品入口验证隔离目录、增量、结果与路径动作。

## 完成记录

- `dotnet build src/DeskKit.App` 0 个警告、0 个错误。`dotnet test` 通过 Core 40 项、Engine 1 项。
- `dotnet publish` 发布 App 和 CLI 的 win-x64 原生可执行文件，带月历节气基线的 App 为 5,602,304 B。运行 `python tests/smoke/quick-search.py --files` 和 `python tests/smoke/quick-search.py --mounted --files` 返回 0。临时配置范围中递归命中中文文件、删除及改名，未变化记录保持行号，范围之外的同名文件不进入结果。
- Windows 资源管理器实际打开所选 `.lnk` 文件指向的临时目录，Shell 在父目录选中所查文件。合成 Ctrl+Enter 通过私有动作消息，用户 Windows 剪贴板和物理快捷键留待交互验收。
- `data-schemas.md` 的 JSON 和 SQLite FTS5 DDL 已实际解析。对齐仅变更 M2 文档的 `50a53c4`，OpenSpec 严格校验通过 44 项。
