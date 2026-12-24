# update-beta-client Specification

## Purpose

让安装版和便携版用户在桌面内确认并完成正式升级。确保用户从项目首页或托盘获取相同的正式版本，避免将测试包误标为正式发行版。

## Requirements

### Requirement: 正式更新
DeskKit SHALL 自动及手动检查 GitHub 正式版，只在确认后下载校验并升级重启。

#### Scenario: 正式更新
- **WHEN** 已打包的安装版或便携版需要更新
- **THEN** 筛选更高正式版，跳过草稿与预发布，拒绝损坏下载，保留用户数据并支持退出后换包。
