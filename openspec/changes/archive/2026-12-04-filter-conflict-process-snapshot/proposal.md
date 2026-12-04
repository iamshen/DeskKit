# 降低启动冲突进程筛选的驻留成本

提案名称：2026-12-04-filter-conflict-process-snapshot
创建日期：2026-12-04

## Why
单文件格与守护的三对相同部署在启用启动冲突扫描时多约 0.76–0.79 MB 原始工作集。当前扫描先构造整个系统的托管进程列表，再从中选择只需检查的少量进程。

## What Changes
用 Windows 原生进程快照优先按进程名和当前会话缩小候选，只有命中候选并需要深层元数据时才建立托管进程对象。原生快照或会话读取失败时使用现有扫描路径。

## Capabilities
- desktop-conflicts

## Impact
仅影响启动冲突扫描，关联 [驻留活动案](../../2026-12-04-release-host-idle-resources/tasks.md)。
