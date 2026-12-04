## 1. 实现和验收

- [x] 1.1 原生编辑、删除、拖拽和键盘可操作的优先级移动。
- [x] 1.2 原生设置与分类格子联动验证，保留现有配置与兼容字段。
- [x] 1.3 win-x64 Native AOT、相关回归与归档。

## Windows 验收

- SDK 11.0.100。初次实现构建 0 警告和 0 错误；重放到 b07e941 后 `dotnet publish src/DeskKit.App -c Release -r win-x64` 退出 0，生成 6,872,064 字节原生 DeskKit.exe；`dotnet run --project tests/DeskKit.Core.Tests -c Release` 退出 0。
- 在策略案提交 ee215ee 上的规则编辑 AOT 产物运行 `python -B tests/smoke/rules-editor.py` 退出 0，`mouse_drag=True`。脚本验证鼠标所在的 HWND 为隔离列表，再实际拖动第二条到首位并恢复光标。保存后，同一临时文件改由已存在的图片格激活。
- 重放后 `GetCursorPos` 返回 5。用 `DESKKIT_RULE_SMOKE_KEYBOARD_ONLY=1` 复验最终产物，`native_create_edit_delete=True mouse_drag=False keyboard_commands=True four_conditions=True live_reclassification=True cancel=True preserved=True`。验证原生上下移动按钮、四类条件同时匹配、编辑及删除后读回、已开分类格即时刷新，并核对源文件与布局未改动。
- 最终产物通过 `python -B tests/smoke/rules-policy.py`、`python -B tests/smoke/settings-navigation.py` 和 `python -B tests/smoke/fence-organization.py`。
