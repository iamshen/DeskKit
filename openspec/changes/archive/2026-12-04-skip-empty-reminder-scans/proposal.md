# 跳过无提醒源时的重复数据库扫描

提案名称：2026-12-04-skip-empty-reminder-scans
创建日期：2026-12-04

## Why
已有 deskkit.db 时初始提醒任务每五秒打开日历和待办数据库，即使仅含便签也会执行附带建表的查询。先以实际安装核对固定成本，再定位能安全跳过的空分支。

## What Changes
保留五秒时序及活跃扫描语义，验证对仅便签、空源、现有 CLI 写入、同步事务、未来到期、递归和去重的影响。

## Capabilities
- widget-reminder-responsiveness

## Impact
关联 [驻留活动案](../../2026-12-04-release-host-idle-resources/tasks.md)。
