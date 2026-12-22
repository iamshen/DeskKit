# release-github-tags Specification

## Purpose

用公测标签统一 Windows 安装包、便携包和 GitHub 预发布版。确保用户从项目首页或托盘获取相同的公测版本，避免将测试包误标为正式发行版。

## Requirements

### Requirement: 标签发布
DeskKit SHALL 按规范 vX.Y.Z-beta.N 标签构建同版本 MSI 和便携 ZIP，仅发布 GitHub 预发布版并提供 README 直链。

#### Scenario: 标签发布
- **WHEN** 推送有效公测标签
- **THEN** 生成两个同版包并验证发布条件，普通构建无发布权限。
