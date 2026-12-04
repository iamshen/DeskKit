# 评估按需搜索的进程生命周期

提案名称（英文）：2026-12-04-evaluate-search-session-process

创建日期：2026-12-04

## Why

正常接管首次搜索后的宿主工作集会增加，需要判断短生命周期搜索进程的关闭收益及打开成本，并验证热键到真实查询结果的时间，避免通过推迟搜索可用性取得较低的静置读数。

## What Changes

用同基线的诊断 Native AOT 对照，计入宿主、守护与各子进程，记录同一查询可用、实际失焦和跨窗打开结果。诊断开关不进入正式产物。

## Capabilities

补充 mounted-host-performance 计量规则。

## Impact

真实 Explorer 接管的 Windows Sandbox 测量和证据。
