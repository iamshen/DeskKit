## Why

长时间显示便签、待办和月历时，窗口在停止绘制后仍持有 Direct2D 目标、画刷和 DirectWrite 工厂。释放这些资源可降低真实轻办公桌面驻留，并保留已绘制结果。

## What Changes

- 窗口静置后释放绘图对象，在下次绘制需要时重建。
- 对照正式 AOT 的正常宿主和持续可见映射格口径，保留像素、互动与 OLE 回归证据。
- 关联 [M4 父案](../2026-12-04-deliver-widget-suite/tasks.md) 与 [M2 活动性能案](../2026-12-04-release-host-idle-resources/tasks.md)。

## Capabilities

### Modified Capabilities

- `widget-residency`：显示中的轻办公窗口绘制资源可静置释放。

## Impact

- 便签、待办与月历窗口生命周期，及原生测量脚本。
