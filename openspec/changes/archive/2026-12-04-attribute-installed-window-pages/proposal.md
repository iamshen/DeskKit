# 归因实际安装四窗的驻留页

提案名称：2026-12-04-attribute-installed-window-pages
创建日期：2026-12-04

## Why
实际安装四窗超过 25 MB，需要用逐窗口页差异定位稳定可回收的实际资源。已安装二进制和原验收输入保持一致，以便比较归因对既有测量的影响，并排除已验证无收益的方向。

## What Changes
复用同一个已验证 MSI。在隔离 Windows Sandbox 的正常入口做外部只读归因，保留同口径工作集和恢复结果。

## Capabilities
- widget-residency

## Impact
关联 [驻留活动案](../../2026-12-04-release-host-idle-resources/tasks.md)。仅变更复核探针与记录。
