## 1. Everything IPC 与内置降级

- [x] 1.1 接通 Windows Unicode 查询、异步回执和有界超时。
- [x] 1.2 从正常搜索入口验证真实 Everything 的临时文件结果和内置 FTS5 降级。

## 完成记录

- Windows 11 22631，SDK 11.0.100；`dotnet test` 通过 41 项，OpenSpec 严格校验通过 56 项。App 和 CLI 的 win-x64 Native AOT 已发布；在 `2675e08` 上重发并复跑实际服务、缺席与超时，桌匣 EXE 5,877,760 B。
- `python tests/smoke/quick-search.py --everything` 通过。已运行的 Everything 1.4.1.1032 返回唯一临时文件和有效零结果；查询仅包含该临时文件的唯一名称，内置数据库未建立。未启动、停止、安装或改变用户的 Everything。
- `python tests/smoke/quick-search.py --files --fallback` 与 `--files --timeout` 通过。分别验证不可用的隔离实例与接受但不回包的原生 IPC 实例，配置目录 FTS5 均提供可操作的临时文件结果。`--apps --recent` 回归通过，覆盖应用、最近文件、便签和待办。
- 已解析 `data-schemas.md` 中的 JSON 样例和 SQLite FTS5 定义。
