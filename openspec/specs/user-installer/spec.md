# user-installer Specification

## Purpose

用户可使用单个 Windows Installer 软件包安装桌匣及全部运行依赖，在开始菜单中启动应用。安装包使用当前用户的程序目录，并通过系统的安装记录管理版本升级和卸载。

## Requirements

### Requirement: 用户级轻量安装包
DeskKit SHALL 提供包含原生程序及其运行依赖的单个用户级安装包。

#### Scenario: 通过 Windows Installer 部署
- **WHEN** 构建 win-x64 安装包
- **THEN** 安装包包含正常模式所需的原生宿主、守护、命令行及 SQLite，并为当前用户提供程序入口和卸载登记。

### Requirement: 完全卸载时清理自有 Shell 命令
DeskKit SHALL 在用户 MSI 完全卸载时清理指向本安装的登录自启和 Explorer 桌面菜单命令。

#### Scenario: 用户完全卸载或更新
- **WHEN** 用户卸载当前安装
- **THEN** 只清理本安装的自有注册，保留其他副本的命令与用户数据
- **AND** 主要版本升级期间保留已启用的选项

#### Scenario: 程序文件缺失
- **WHEN** 安装的程序文件在卸载前已不存在
- **THEN** 完全卸载仍清理指向该安装的自有注册

#### Scenario: 卸载事务回滚
- **WHEN** 卸载事务失败且 Windows Installer 回滚
- **THEN** 本安装在卸载前的登录与 Explorer 注册保持

### Requirement: 发行升级按实际安装复验
DeskKit SHALL 通过真实每用户安装验证版本替换和原有资料持续可读。

#### Scenario: 在已使用的旧版上安装新版
- **WHEN** 已经在旧版创建轻办公数据、布局、设置和图片便签，再执行同一产品系列的新版 MSI
- **THEN** 安装指向新版载荷，原有资料能够按正常入口和原生窗口再次打开。

### Requirement: 运行中覆盖安装
用户级 MSI SHALL 在主要升级替换文件前正常退出本安装的运行实例，退出失败须中止升级，成功后按升级前的运行状态启动新版。
#### Scenario: 手动升级正在运行的旧版
- **WHEN** 用户运行新版 MSI 且旧版正在运行
- **THEN** 旧进程先退出，新版仅启动一次且桌面菜单可打开设置，用户数据保留
#### Scenario: 旧版未运行
- **WHEN** 用户升级已关闭的旧版
- **THEN** 安装成功后不自动启动应用
