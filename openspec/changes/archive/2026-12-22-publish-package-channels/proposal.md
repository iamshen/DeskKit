# 公测渠道首次分发与校验环境
## Why
托管运行器自带的 WinGet 版本低于社区要求的清单架构，导致有效的公测清单被拒绝。用户也需要从项目首页找到已经可用的安装命令。
## What Changes
发布打包前检查 WinGet 版本，按需更新并严格校验。记录首次发布结果，公开已可用的渠道。
## Capabilities
- package-channels
## Impact
GitHub Actions 打包环境、README 与交付文档，不改变客户端和已发布标签。
