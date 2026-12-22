## ADDED Requirements

### Requirement: 渠道许可一致
新发布清单 SHALL 在 WinGet、Scoop 标识 MIT，并在 WinGet、Chocolatey 引用该版本的 LICENSE。

#### Scenario: 打包渠道
- **WHEN** 生成采用 MIT 的公测包清单
- **THEN** 三个渠道均反映该许可，许可证链接与下载标签一致。
