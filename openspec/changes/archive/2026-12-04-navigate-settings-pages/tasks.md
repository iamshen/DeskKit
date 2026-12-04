## 1. 设置页导航

- [x] 1.1 提供五页导航、可访问标签、跨页保留输入与按需窗口生命周期。
- [x] 1.2 从 Native AOT 程序验收键盘、可访问名称、重开及既有设置。

## 完成记录

- `dotnet build src/DeskKit.App` 0 个警告、0 个错误；`dotnet test` 41 项通过。App 与 CLI 的 win-x64 原生发布成功，App 在 `9f0f894` 基线上复跑 AOT，EXE 为 6,720,512 字节。OpenSpec 严格校验通过 70 项。
- `python -B tests/smoke/settings-navigation.py` 核对 MSAA 的导航名和全部页名、真实列表方向键事件、Tab 焦点顺序、可见页、跨页草稿、保存/取消和关闭销毁控件后重开。
- `calendar-settings.py`、`everything-settings.py`、`index-settings.py`、`index-rebuild.py`、`search-hotkey.py`、`widget-sync.py` 回归通过；`widget-sync-watch.py` 用正常宿主和隔离便携资料通过监听、同步和重启恢复。
