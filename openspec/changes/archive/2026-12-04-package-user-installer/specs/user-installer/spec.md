## ADDED Requirements

### Requirement: 用户级轻量安装包
DeskKit SHALL 提供包含原生程序及其运行依赖的单个用户级安装包。

#### Scenario: 通过 Windows Installer 部署
- **WHEN** 构建 win-x64 安装包
- **THEN** 安装包包含正常模式所需的原生宿主、守护、命令行及 SQLite，并为当前用户提供程序入口和卸载登记。
