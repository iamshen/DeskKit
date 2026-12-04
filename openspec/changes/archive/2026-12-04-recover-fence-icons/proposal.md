# 恢复图标读取失败的格子

提案名称：2026-12-04-recover-fence-icons
创建日期：2026-12-04

## Why
原生图标工作进程的一批请求超时后，格子把未得到回应的项记为无图标。图标已经可读取时，已有文件名的格子可能一直不更新。

## What Changes
保留健康首帧的原生图标。在通信失败时显示文件名，并对当前视口内确认未读完的图标异步复试一次。

## Capabilities
- fence-refresh-latency

## Impact
影响 Shell 图标批协议响应和窗体缓存，关联 [挂载首帧离群诊断](../2026-12-04-trace-mounted-first-frame-outlier/delivery.md)。
