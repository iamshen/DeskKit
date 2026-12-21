## 本地交付

- 特性分支 `change/2026-12-04-deliver-widget-suite`。
- 目标分支 `main`。
- 建案提交 `docs(m4): 建立轻办公套件验收父案`。
- 归档提交 docs(m4): 归档轻办公验收并保留双屏实测缺口。

## 归档复核

本地 main 64a47d1，产品源码 7026d0e。[任务清单](tasks.md) 30/31。按用户对设备条件的调整，保留 4.6 未勾选，后续有设备时按原场景补测。

- Windows 22621 单屏已有[截图 Ctrl+V 像素比对](../2026-12-04-preserve-note-screenshot-colors/tasks.md)、[Explorer 拖入、Win+D 和重启原图](../2026-12-04-verify-note-explorer-drop/delivery.md)。[1.0.21](../2026-12-21-verify-release-7026d0e/delivery.md)另测 22631 单屏三类窗口选屏、重启、离线回退及同步，22621 实装图片重开、升级与恢复。
- dotnet run --project tests/smoke/widget-placement -c Release 退出 0，150 组模拟几何及固定设备回退和返回通过。未覆盖 24H2+ 实际副屏固定后重启、混合 DPI、人工锁屏和热插拔。
- [五阶段清单](../2026-12-21-audit-release-1-0-19/delivery.md)之后的产品差异仅涉及图标缓存与显示器定位。见[滚动缓存](../2026-12-21-bound-fence-icon-lru/delivery.md)和[取整边界](../2026-12-21-clamp-widget-physical-bounds/delivery.md)。当前运行中可接收入站同步，早期设计中的仅重启导入已由 4.15 更新。
