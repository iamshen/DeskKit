# 发布 App win-x64 Native AOT 的训练方法布局

## Why

正式安全挂载的两对原型均通过覆盖训练减少约 0.84 MB 的四窗 EXE 驻留。需要用最新源码训练顺序并验证真正的 MSI 安装收益，同时保留正常发布、冷启动、像素刷新和 Explorer 恢复。

## What Changes

从同一主线提交再训练启动和 GUI 位图，加入仅默认用于 App win-x64 Native AOT 的排序资源。可从命令行提供其他顺序或关闭默认值。使用同源码双 MSI 交错实测后决定保留。

## Capabilities

mounted-host-performance。

## Impact

App 发布排序，验证采用隔离 Windows Sandbox。
