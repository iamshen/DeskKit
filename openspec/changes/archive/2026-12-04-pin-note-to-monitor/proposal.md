## Why

多显示器用户需要将某一张便签固定到所选显示器。显示器暂时离线时，便签应可继续使用，并在原显示器重新连接后返回。

## What Changes

- 在便签系统菜单提供原生显示器选择和取消固定。
- 按张保存显示器归属及逻辑坐标，兼容已有位置数据。
- 父案 [M4 轻办公套件](../2026-12-04-deliver-widget-suite/tasks.md)。

## Capabilities

### Modified Capabilities

- `desktop-note-windows`：便签显示器归属。

## Impact

- App 与原生冒烟。沿用现有 SQLite 便签几何字段。
