# update-beta-client Specification

## Purpose

让安装版和便携版用户在桌面内确认并完成公测升级。确保用户从项目首页或托盘获取相同的公测版本，避免将测试包误标为正式发行版。

## Requirements

### Requirement: 公测更新
DeskKit SHALL 自动及手动检查 GitHub 公测版，只在确认后下载校验并升级重启。

#### Scenario: 公测更新
- **WHEN** 已打包的安装版或便携版需要更新
- **THEN** 筛选更高公测版，拒绝损坏下载，保留用户数据并支持退出后换包。
