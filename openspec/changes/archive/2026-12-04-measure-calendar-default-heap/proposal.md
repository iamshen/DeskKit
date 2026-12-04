## Why

静置归因发现打开原生月历后默认堆多驻留约 0.64–0.91 MB，而 `HeapWalk` 活跃分配只增加约 18–24 KB。验证 Windows 默认堆是否能归还其中的空闲页。关联 `2026-12-04-release-host-idle-resources`。

## What Changes

- 在隔离预览中交错对比默认堆空闲缓存优化与空操作，独立采集提交量、驻留量、活动分配、USER/GDI 对象及原生导航耗时。
- 产品改动以稳定的净收益为前提。保留月历原生按钮和无障碍行为。

## Impact

范围为现有 Windows 月历、Native AOT 诊断和性能验收记录。
