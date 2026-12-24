# package-channels Specification

## Purpose

让 Windows 用户通过 WinGet、Scoop 和 Chocolatey 获取同一正式版本，并由安装渠道负责后续升级。

## Requirements

### Requirement: 正式包管理器分发
DeskKit SHALL 从同一次正式的 MSI、ZIP 和 SHA256SUMS 生成 WinGet、Scoop、Chocolatey 包，只有官方仓库标签发布成功后才能向对应源提交。

#### Scenario: 生成及发布
- **WHEN** 发布一个正式标签
- **THEN** 三个渠道使用该标签的固定地址和实测哈希，缺少密钥时明确提示并保留产物，普通构建和手动演练不提交

#### Scenario: 管理升级
- **WHEN** 通过包管理器安装
- **THEN** 不启动内置升级，Scoop 升级保留数据，直接安装继续使用原有更新流程

### Requirement: 渠道许可一致
新发布清单 SHALL 在 WinGet、Scoop 标识 MIT，并在 WinGet、Chocolatey 引用该版本的 LICENSE。

#### Scenario: 打包渠道
- **WHEN** 生成采用 MIT 的正式包清单
- **THEN** 三个渠道均反映该许可，许可证链接与下载标签一致。

### Requirement: 渠道清单校验环境
发布打包工作流 SHALL 使用支持清单架构版本的 WinGet 客户端验证安装信息。

#### Scenario: 托管运行器客户端过旧
- **WHEN** 运行器预装的 WinGet 版本早于清单架构
- **THEN** 更新校验工具并执行完整的清单校验，失败时不发布

### Requirement: Chocolatey 审核等待
Chocolatey 发布作业 SHALL 串行检查最近已提交的包（含历史正式包），等待其离开审核队列后才上传，其他渠道独立执行。

#### Scenario: 上一包仍在审核
- **WHEN** 最近已提交版本处于 Submitted，即使中间存在未上传的标签
- **THEN** 定时复查，转为 Approved 或 Exempted 后继续，超时或持续查询失败时不得上传

#### Scenario: 正式版和同版本公测标签并存
- **WHEN** 上一正式版仍在审核，而同版本的公测包已经通过
- **THEN** 按语义版本降序优先检查正式版，只有该版本未上传时才继续检查更早的包

#### Scenario: 重跑和首次发布
- **WHEN** 目标已提交或尚无历史包
- **THEN** 已提交目标不重复上传，首次发布无需等待

#### Scenario: 已发布标签的单渠道补发
- **WHEN** 旧标签的 Chocolatey 作业因上一包在审而失败，需要自动补发
- **THEN** GitHub Actions 核对上一包通过、目标缺失、原作业和工件身份后只重跑该渠道一次，已提交或重试完成时停止轮询
