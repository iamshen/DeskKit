## 1. Everything IPC 与内置降级

- [x] 1.1 接通 Windows Unicode 查询、异步回执和有界超时。
- [x] 1.2 从正常搜索入口验证真实 Everything 的临时文件结果和内置 FTS5 降级。

## 完成记录

- Windows 11 22631，SDK 11.0.100；`dotnet test` 通过 41 项，OpenSpec 严格校验通过 56 项。App 和 CLI 的 win-x64 Native AOT 已发布；在 `2675e08` 上重发并复跑实际服务、缺席与超时，桌匣 EXE 5,877,760 B。
- `python tests/smoke/quick-search.py --everything` 通过。已运行的 Everything 1.4.1.1032 返回唯一临时文件和有效零结果；查询仅包含该临时文件的唯一名称，内置数据库未建立。未启动、停止、安装或改变用户的 Everything。
- `python tests/smoke/quick-search.py --files --fallback` 与 `--files --timeout` 通过。分别验证不可用的隔离实例与接受但不回包的原生 IPC 实例，配置目录 FTS5 均提供可操作的临时文件结果。`--apps --recent` 回归通过，覆盖应用、最近文件、便签和待办。
- 已解析 `data-schemas.md` 中的 JSON 样例和 SQLite FTS5 定义。

### 64f6568 发布包复验

Windows 11 22631，解压 DeskKit-64f6568-win-x64-portable.zip，ZIP SHA-256 为 4747188310d4f26fdd0864272085fcb9d2d39ca1fef9611c8ade880251907049，DeskKit.exe SHA-256 为 d8c6ae896f4530c1f9b3e66989cab70b29e354b7bccedda686108e47e839f219。用同包 CLI，执行 quick-search.py --published-app <解包 EXE>，分别传入 --everything、--files --fallback、--files --timeout，三组均退出 0。真实 Everything 命中唯一临时文件并返回有效空结果，未生成降级数据库。缺席和不回包两组均由 FTS5 返回配置目录中的文件，中文、重命名、删除、原生 Explorer 定位及打开通过。三组分别核验 Alt+X 注册，发送 WM_HOTKEY 进入面板。先前同机并行宿主已占用快捷键时，降级组在打开面板处退出 1；待该宿主退出后复跑全部三组。
