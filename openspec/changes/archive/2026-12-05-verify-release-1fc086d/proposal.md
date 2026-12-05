# 2026-12-05 发布并验收 DeskKit 1.0.13

## Why

主线已包含待办折叠查询、图片便签异步解码和 Recent 管道回收。需要用同源发行载荷核对正常安装、旧版升级和正式性能门槛。

## What Changes

固定 `1fc086d` 发布 Win64 Native AOT ZIP 及每用户 MSI，保留旧版 ZIP/MSI。真实 Windows Sandbox 分开验证从 1.0.12 升级的独立资料以及干净安装的文本、PNG 四窗、启动、动态刷新和恢复。
