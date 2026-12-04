## Why
格子渲染已经识别布局中的全局不透明度，但设置中心只能查看外观。需要从正常入口调整所有继承全局样式的格子，并保留独立设置的单格样式。

## What Changes
在外观页编辑全局不透明度，保存后重绘已有窗口。

## Capabilities
新增 global-fence-opacity。

## Impact
Core 布局、Host 格子重绘、App 设置。
