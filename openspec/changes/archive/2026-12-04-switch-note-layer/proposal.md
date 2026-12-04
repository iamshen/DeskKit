## Why

用户需要按张选择让便签留在桌面层，或将当前便签置于普通应用窗口之上。切换层级时应保留正文、显示位置和已启用的显示选项。

## What Changes

- 由便签的系统菜单切换嵌入桌面层与窗口置顶，并按张保存。
- 复用 DeskKit 已有的 Explorer 宿主探测与复挂载。
- 父案 [M4 轻办公套件](../2026-12-04-deliver-widget-suite/tasks.md)。

## Capabilities

### Modified Capabilities

- `desktop-note-windows`：便签桌面层级。

## Impact

- App、Host、Widgets 及原生窗口冒烟。
