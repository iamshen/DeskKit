# 验证轻办公双端快照和断线恢复

提案名称：2026-12-04-verify-widget-sync-two-peers
创建日期：2026-12-04

## Why
M4 4.15 已验证运行中导入。本案补齐实际文件同步程序、双端传输和连接中断后的恢复证据，并确认离线生成的快照能在接收方原进程中自动应用。

## What Changes
以独立 Syncthing 实例连接主机与 Windows Sandbox，验证两端正常 DeskKit 的实际发布、双向传输、断线期间暂不抵达和重新联网后的自动入站。

## Capabilities
- widget-sync-watch

## Impact
只使用临时便携数据和合成文档。关联 [M4 父案](../../2026-12-04-deliver-widget-suite/tasks.md)。
