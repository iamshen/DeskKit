# 降低可见四窗的托管工作集

提案名称：2026-12-04-reduce-visible-widget-residency
创建日期：2026-12-04

## Why
实际四窗静置时存在已失去引用但尚未进入自然收集的短生命周期对象。需要验证更适合小型桌面宿主的新生代分配预算。

## What Changes
调整 App Native AOT 产物的新生代分配预算。交替测量相同构建与实际窗口，保留启动、目录刷新和轻办公功能检查。

## Capabilities
- widget-residency

## Impact
影响 App 及同 EXE 启动的短生命周期子进程。无数据迁移。关联 [驻留活动案](../../2026-12-04-release-host-idle-resources/tasks.md)。
