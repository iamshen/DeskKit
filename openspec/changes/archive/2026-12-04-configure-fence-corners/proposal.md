## Why
布局已有 corner_radius 字段，但外框始终按固定半径绘制。用户应能从设置中心调整格子圆角并保留既有布局外观和单格覆盖。

## What Changes
外观页增加以 DIP 表示的圆角设置，沿用 8 DIP 默认值。

## Capabilities
新增 fence-corner-settings。

## Impact
Core 布局、Host Direct2D 和 App 外观页。
