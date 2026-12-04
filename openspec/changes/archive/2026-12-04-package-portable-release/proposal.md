# 2026-12-04 制作便携发布包

## Why
用户需要一份解压即用的 Windows x64 产品包，其中宿主、恢复守护、命令行及 SQLite 原生依赖必须来自同一次真实发布，便携数据须跟随程序目录。

## What Changes
提供仓库内可复跑的打包命令，输出 zip 并验证解压后的正常入口。

## Capabilities
- portable-release

## Impact
发布脚本、README 与隔离冒烟。
