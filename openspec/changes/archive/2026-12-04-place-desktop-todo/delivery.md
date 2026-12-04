## Commit

- `feat(widgets): 设置桌面待办层级与显示器`

## Evidence

- Windows 11 22631、.NET SDK 11.0.100，App/CLI 真正完成 win-x64 Native AOT 发布。
- `python -X utf8 -B tests/smoke/widget-panel-window.py` 在零格子布局正常宿主读回 Explorer 父层及图标层相对顺序、原生置顶、PMv2、嵌入及置顶下原生选屏、位置和句柄保留、待办编辑、重启、离线回退、取消固定，独立设置未知键保持原值。
- `powershell.exe -NoProfile -File tests/smoke/todo-panel.ps1` 验证原生列表、MSAA、完成折叠、复发和重启；`python -X utf8 -B tests/smoke/quick-search.py --mounted` 验证常驻宿主从搜索打开嵌入的待办与便签。
- 本机单屏，未更改全局显示设置。实际 Win+D、拔插副屏与跨 DPI 由 M4 父案继续跟踪。
