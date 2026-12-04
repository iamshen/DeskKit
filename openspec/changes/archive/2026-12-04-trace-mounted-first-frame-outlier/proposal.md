# 分段排查同步监听测量的首帧离群

提案名称：2026-12-04-trace-mounted-first-frame-outlier
创建日期：2026-12-04

## Why
正式安全挂载的同步监听夹具第二轮首次提交 2,214.95 ms。用同一已发布原生二进制核对真实首帧与观察延时，定位发生在同步前还是同步后台。

## What Changes
在隔离便携安全挂载交替开关同步，记录父进程创建、原生提交的实际图标数、挂载和守护。若需要，用同源诊断分段验证图标握手。

## Capabilities
- mounted-host-performance

## Impact
关联 [已有同步监听测量](../2026-12-04-measure-mounted-sync-watcher/tasks.md)。
