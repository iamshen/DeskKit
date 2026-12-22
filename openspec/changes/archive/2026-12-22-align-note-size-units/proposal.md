# 统一便签字号单位

提案名称（英文）：`2026-12-22-align-note-size-units`

创建日期：2026-12-22

## Why

便签原生菜单和轻办公设置以 px 标注字号，却按每屏 DPI 换算，外观页的格子字号使用 DIP。两个入口的单位差异容易让用户误判缩放行为。

## What Changes

便签字号在设置中心和单张便签菜单统一显示 DIP，沿用原字号范围、存储值和缩放计算。

## Capabilities

- align-note-size-units

## Impact

便签字号菜单、设置页、默认字号规格与回归夹具
