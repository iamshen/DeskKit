# 并行读取格子首帧图标

提案名称：2026-12-04-overlap-fence-icon-startup
创建日期：2026-12-04

## Why
当格子包含可见文件，宿主串行启动图标读取器，随后准备窗口与绘制资源。首帧已经使用真实 Shell 图标，因此要减少等待时间，同时保留完整首帧。

## What Changes
比较窗口准备阶段并行读取、提前启动读取器、提前提交路径和仅限启动第一批四种方案。交付能识别完整首帧与进程退出的配对探针，并按实测决定是否保留候选。

## Capabilities
- desktop-fence-rendering

## Impact
涉及格子渲染和既有图标读取进程。关联 [可见组合性能活动案](../../2026-12-04-release-host-idle-resources/tasks.md)。
