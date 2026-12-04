# 持久化桌面格子布局

提案名称（英文）：`2026-12-04-persist-fence-layout`

创建日期：2026-12-04

## Why

M2 需要通过 [布局数据规范](../../../specs/data-schemas.md)保存每台显示器的格子布局，并在屏幕或分辨率变化时恢复可见位置。

## What Changes

加载与保存便携或常规数据目录中的 `layout.json`。按设备和分辨率选择快照，处理拔屏和工作区变小时的回退及夹紧，并提供原生 CLI 读写验收入口。

## Capabilities

新增 `fence-layout-storage`。

## Impact

涉及 Core 布局模型与存储、Cli 诊断和仓库测试。渲染、启用文件映射与显示拓扑接入由其他 M2 子案负责。
