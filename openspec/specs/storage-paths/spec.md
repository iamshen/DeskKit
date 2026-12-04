# storage-paths Specification

## Purpose

为 DeskKit 提供常规与便携模式的本地配置、数据、缓存和日志目录，并在桌面接管前确认这些目录可写。

## Requirements

### Requirement: 初始化存储目录

DeskKit SHALL 根据主程序同目录的 `portable.flag` 文件选择绝对路径，在桌面接管前创建并验证所选目录可写。

#### Scenario: 常规模式

- **WHEN** 主程序同目录没有 `portable.flag` 文件
- **THEN** 配置与数据使用 `%APPDATA%\DeskKit`，缓存与日志使用 `%LOCALAPPDATA%\DeskKit`

#### Scenario: 便携模式

- **WHEN** 主程序同目录存在 `portable.flag` 文件
- **THEN** 配置与数据使用主程序同目录的 `data`，缓存与日志使用主程序同目录的 `cache`，当前工作目录不影响结果

#### Scenario: 存储目录初始化失败

- **WHEN** 无法创建或写入所选存储目录
- **THEN** 主程序报告初始化失败，以非零状态退出，并保留原生桌面

### Requirement: 从常规设置查看存储位置
DeskKit SHALL 显示运行中的便携模式状态和完整的数据目录，并提供打开目录的操作。

#### Scenario: 打开当前数据目录
- **WHEN** 用户在常规设置打开数据目录
- **THEN** Windows Shell 打开当前实例正在使用的数据目录
