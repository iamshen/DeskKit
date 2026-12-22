# 升级 GitHub Actions 至 Node.js 24

提案名称（英文）：`2026-12-22-upgrade-actions-node24`

创建日期：2026-12-22

## Why

签名演练运行 50980112273 出现 Node.js 20 弃用警告。公测构建和渠道发布也引用同代操作，需要一起升级并验证工件传输。

## What Changes

升级 checkout、setup-dotnet、upload-artifact 和 download-artifact。演练从 GitHub 下载后逐文件核对 SHA256。

## Capabilities

- release-github-tags

## Impact

仅影响两个工作流和工程记录，不改变权限、标签、正式签名或发布条件。
