## 1. 最近文档

- [x] 1.1 解析 Windows Recent 与合并独立的文件打开记录。
- [x] 1.2 从隔离原生预览验证最近顺序、去重、空查询与真实路径定位。

## 完成记录

- `dotnet build src/DeskKit.App` 0 个警告、0 个错误。App 与 CLI 的 win-x64 Native AOT 发布成功。
- `python tests/smoke/quick-search.py --recent --apps` 返回 0。隔离的 Windows 原生 `.lnk` 与 DeskKit 缓存记录合并后得到两条去重文档，失效链接不展示；空查询按时间、中文关键词按原始名称查找，资源管理器实际选中原始文件。未主动添加 Windows Recent 或打开真实用户文档。
