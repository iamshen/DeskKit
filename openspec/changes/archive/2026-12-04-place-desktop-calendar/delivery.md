## Commit

- `feat(widgets): 设置桌面月历层级与显示器`

## Evidence

- Windows 11 22631 x64、.NET SDK 11.0.100。App/CLI 保留实际 win-x64 Native AOT 产物。
- `python -X utf8 -B tests/smoke/widget-panel-window.py --calendar` 在真实正常宿主验证 Explorer 原生父层和图标层顺序、置顶、PMv2、日期控件与窗口位置、原生日程对话框、独立设置、选屏、离线主屏回退、重启及解除固定。同一发布的待办场景同时通过。
- `calendar-panel.py`、`calendar-events.py`、`calendar-upcoming.py` 与 `calendar-settings.py` 通过原生回归，覆盖日期及农历、日程保存、跨月、多种复发、近期预览，及设置的现场应用和重启。
- 单屏环境使用空布局便携数据。物理 Win+D、双屏插拔和跨 DPI 仍由 M4 父案复验。
