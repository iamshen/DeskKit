# 测量首次启动缺省文件异常

提案名称：2026-12-04-measure-missing-startup-files
创建日期：2026-12-04

## Why
正常安装且无自定义设置时，启动路径上的多个文件读取处理缺失异常。需要区分源码上的可能分支与实机抛出，确定它们是否带来可重复的启动时延或驻留负担。

## What Changes
用真实 MSI 在隔离 Explorer 启动，记录缺省文件的异常类型、次数和发生阶段。若实证支持，做同源无诊断发行对照，保留正在变化的文件以及非不存在错误的语义。

## Capabilities
- mounted-host-performance
