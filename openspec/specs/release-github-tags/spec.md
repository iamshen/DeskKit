# release-github-tags Specification

## Purpose

用公测标签统一 Windows 安装包、便携包和 GitHub 预发布版。确保用户从项目首页或托盘获取相同的公测版本，避免将测试包误标为正式发行版。

## Requirements

### Requirement: 标签发布
DeskKit SHALL 按规范 vX.Y.Z-beta.N 标签构建同版本 MSI 和便携 ZIP，仅发布 GitHub 预发布版并提供 README 直链。

#### Scenario: 标签发布
- **WHEN** 推送有效公测标签
- **THEN** 生成两个同版包并验证发布条件，普通构建无发布权限。

### Requirement: 公开许可和代码签名政策
项目 SHALL 在首页公开 MIT 许可及 Code signing policy，后续 GitHub 公测发布说明链接该政策，并准确披露签名状态、责任人和更新隐私行为。

#### Scenario: 尚未获批
- **WHEN** 用户查阅首页或新公测发布说明
- **THEN** 能访问签名政策，明确当前未获签名以及自动检查更新的网络行为。
