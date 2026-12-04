# 恢复 Native AOT 映像探针的采页入口

## Why

共享驻留页采样移动到独立模块后，已归档的 Native AOT 映像布局探针仍调用旧模块。实际运行在首次静置将无法读取主程序驻留页，已归档的实测流程随之中断。

## What Changes

从共享驻留页模块加载 Windows 原始采样和模块归因，在同一对原生发布物上重新执行真实宿主和守护采样。

## Capabilities

mounted-host-performance。

## Impact

只修复探针依赖和复跑证据。
