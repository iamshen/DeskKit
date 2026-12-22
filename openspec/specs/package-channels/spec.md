# package-channels Specification

## Purpose

让 Windows 用户通过 WinGet、Scoop 和 Chocolatey 获取同一公测版本，并由安装渠道负责后续升级。

## Requirements

### Requirement: 公测包管理器分发
DeskKit SHALL 从同一次公测的 MSI、ZIP 和 SHA256SUMS 生成 WinGet、Scoop、Chocolatey 包，只有官方仓库标签预发布成功后才能向对应源提交。

#### Scenario: 生成及发布
- **WHEN** 发布一个公测标签
- **THEN** 三个渠道使用该标签的固定地址和实测哈希，缺少密钥时明确提示并保留产物，普通构建和手动演练不提交

#### Scenario: 管理升级
- **WHEN** 通过包管理器安装
- **THEN** 不启动内置升级，Scoop 升级保留数据，直接安装继续使用原有更新流程
