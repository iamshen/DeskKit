# 验收九项目骨架的 Windows 原生发布

提案名称（英文）：`2026-12-04-verify-native-aot-baseline`

创建日期：2026-12-04

## Why
后续桌面宿主依赖 .NET 11 Native AOT 与 CsWin32 的实际编译与链接结果。建立可复现的本地基线后才能验收后续业务增量。

## What Changes
收口 Stage 0 骨架与归档基线，验证 win-x64 发布。

## Capabilities
native-aot-baseline

## Impact
源代码骨架、项目配置、基线文档及构建工作流。
