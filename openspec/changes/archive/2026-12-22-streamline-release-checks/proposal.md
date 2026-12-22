# 简化构建和发布检查

提案名称（英文）：2026-12-22-streamline-release-checks

创建日期：2026-12-22

## Why

用户要求移除独立测试目录。解决方案、打包和签名演练仍引用其中的文件，必须同步解耦才能继续交付安装版和便携版。

## What Changes

移除测试工程及常规测试步骤，发布检查由 scripts/checks 承载，忽略根目录本地 artifacts 产物。

## Capabilities

- release-github-tags
- local-delivery

## Impact

调整构建入口、工作流和文档。保留已有工作树和进行中的验收清单，不触发远程发布。
