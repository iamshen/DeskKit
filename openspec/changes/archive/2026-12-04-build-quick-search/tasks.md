## 1. 快捷搜索

- [x] 1.1 实现只读用户资料快照、FTS5 索引和查询。
- [x] 1.2 接通原生面板、热键、托盘/桌面菜单与具体项目的打开动作。
- [x] 1.3 从 Native AOT 产品入口在独立临时资料中验证查询、焦点、键盘及释放。

## 完成记录

- 基线 `0cd9c24`，Windows 11 Build 22631、SDK 11.0.100。`dotnet build` 0 个警告、0 个错误；`dotnet test --no-build` 通过 Core 40 项与 Engine 1 项。`openspec validate --all --strict` 通过 37 项。
- `dotnet publish src/DeskKit.App -c Release -r win-x64` 与 `dotnet publish src/DeskKit.Cli -c Release -r win-x64` 真实原生发布，EXE 分别为 5,524,480 B、5,016,064 B。
- `python tests/smoke/quick-search.py` 与 `python tests/smoke/quick-search.py --mounted` 均通过。核对系统热键注册和退出释放、`WM_HOTKEY`、托盘和桌面菜单的同会话路由、原生窗口尺寸和圆角区域、选中行绘制、中文长短字面匹配、便签正文、Tab/方向键/Enter、精确便签与待办、关闭和重开。预览逐字节核对源 SQLite 文件，挂载以临时便携数据和空格子布局读回便签及待办表。
- 对发布版重新执行 `DesktopMenuSmoke.exe`，临时应用蜂巢启用、更新、卸载 6 个动词，真实二次启动转交六项，保留 ACTIVATE、PING、异常输入与离线退出。
- `python tests/smoke/quick-search.py --desktop-input` 已确认产品持有 Alt+X，远程桌面的 `SendInput` 返回 WinError 5。真实前台按键、失焦的人工验证与 DWM 阴影视觉检查待具备交互条件的实机复验。
