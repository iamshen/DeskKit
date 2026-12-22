# publish-beta-eight Specification

## Purpose

在新一轮公测标签推送前同步仓库首页的版本和安装包、便携包下载入口，保证下载地址指向同一版本并可与发布文件校验。

## Requirements

### Requirement: 更新第八次公测下载入口

README 必须（MUST）同时指向 v1.0.22-beta.8 的 MSI 和便携 ZIP，标签与发布提交一致，只发布预发布版。

#### Scenario: 从界面复核

- **WHEN** 检查 README 中的版本、文件名、两条直链和发布脚本版本验证。发布后另查工作流、预发布标记及下载哈希。
- **THEN** README 必须（MUST）同时指向 v1.0.22-beta.8 的 MSI 和便携 ZIP，标签与发布提交一致，只发布预发布版。
