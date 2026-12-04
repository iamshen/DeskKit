## Why
启动时 Fences 检测枚举 Explorer 的所有 ProcessModule。本机 411 个模块每次读取耗时 119～147 ms，占用了冷启动预算。需要在维持厂商核验与冲突阻断的同时减少同步开销。

## What Changes
用 Windows 模块快照筛选候选名，只为命中文件读取版本信息；快照失败回退原方法。

## Capabilities
新增 shell-conflict-scan。

## Impact
Host 冲突检测。
