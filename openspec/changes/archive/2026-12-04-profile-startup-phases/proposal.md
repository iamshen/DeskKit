## Why
新便携目录的首次启动三次实测中有一次超过两秒，而相同包恢复已有便签只需约两百毫秒。需要在同一计量起点区分进程创建、托盘窗口出现和消息循环可响应的时间。

## What Changes
现有启动实测保留原指标并报告各阶段耗时。

## Capabilities
新增 portable-startup-profiling。

## Impact
仅启动实测脚本。
