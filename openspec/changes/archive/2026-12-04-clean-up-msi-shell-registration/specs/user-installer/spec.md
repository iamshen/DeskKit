## ADDED Requirements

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
