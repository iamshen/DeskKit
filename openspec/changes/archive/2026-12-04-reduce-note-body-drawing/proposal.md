## Why

Markdown 便签的可见绘图在人为静置后已有释放机制。仍需查明首帧是否必须在这个尺寸较小的原生控件创建硬件绘制目标，以及相关驱动页的成本。

## What Changes

- 对照 Markdown 便签的默认硬件目标与 Direct2D 软件 DC 目标。
- 相同便携宿主场景验证像素、滚动、编辑及原始工作集。
- 关联 [M4 父案](../2026-12-04-deliver-widget-suite/tasks.md) 和 [空闲绘制资源](../archive/2026-12-04-release-widget-drawing/tasks.md)。

## Capabilities

### Modified Capabilities

- `widget-residency`：便签正文原生绘制目标的工作集对照。

## Impact

- Markdown 便签正文的 Direct2D DC 目标，原有 DirectWrite 排版和格子硬件绘制保留。
