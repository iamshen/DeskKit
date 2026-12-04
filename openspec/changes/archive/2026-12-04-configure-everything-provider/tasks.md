## 1. Everything 偏好

- [x] 1.1 在设置中心接入已存在的优先联动字段和即时会话切换。
- [x] 1.2 使用 Native AOT 实际窗口验证本地和 Everything 切换、重启及未知字段保留。

## 完成记录

- 在 `4782c2d` 上 `dotnet publish src/DeskKit.App -c Release -r win-x64` 完成原生代码生成，EXE 为 6,541,824 字节。Windows 11 22631 和已运行的 Everything 1.4.1.1032 上，`python -B tests/smoke/everything-settings.py` 验证原生复选框、取消保存、两种文件来源、三次进程启动及并发写入的未知字段保留。
- `python -B tests/smoke/index-settings.py` 和 `python -B tests/smoke/search-hotkey.py` 回归通过。OpenSpec 严格校验 63 项通过。Everything 验收查询只包含唯一临时文件名。
