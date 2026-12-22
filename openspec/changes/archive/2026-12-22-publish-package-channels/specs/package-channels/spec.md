## ADDED Requirements
### Requirement: 渠道清单校验环境
发布打包工作流 SHALL 使用支持清单架构版本的 WinGet 客户端验证安装信息。

#### Scenario: 托管运行器客户端过旧
- **WHEN** 运行器预装的 WinGet 版本早于清单架构
- **THEN** 更新校验工具并执行完整的清单校验，失败时不发布
