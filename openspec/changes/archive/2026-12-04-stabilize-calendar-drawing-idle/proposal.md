## Why

正式四窗组合中，关闭月历后减少约 10.7 MB 工作集。月历持续可见时仍有可避免的图形驻留，需要查明触发过程并保留界面绘制。

## What Changes

- 查明月历静置时图形对象的释放与重建。
- 保留 Direct2D/DirectWrite 日期、农历、圆环、列表、键盘和显示器行为。
- 使用 [正式 M5 组合](../archive/2026-12-04-measure-m5-mounted-host/tasks.md) 验收。

## Capabilities

### Modified Capabilities

- `widget-residency`：常驻可见月历的绘图资源。

## Impact

- App 月历与 Host 绘制，及隔离性能和像素验证。
