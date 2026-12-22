# 标签发布

## Why
推送有效公测标签时需要可重复、可核验的交付流程。

## What Changes
按规范 vX.Y.Z-beta.N 标签构建同版本 MSI 和便携 ZIP，仅发布 GitHub 预发布版并提供 README 直链。

## Capabilities
### New Capabilities
- release-github-tags

## Impact
复用 Windows AOT、SQLite 训练和 WiX，校验 MSI 范围与 EXE 版本。独立发布作业仅下载成品，禁止替换已发布版本。
