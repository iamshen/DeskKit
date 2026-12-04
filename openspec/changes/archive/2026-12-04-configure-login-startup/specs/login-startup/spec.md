## ADDED Requirements

### Requirement: 配置当前用户登录启动
DeskKit SHALL 按用户在设置窗口保存的选择注册或移除当前安装的登录启动项，支持含空格路径，并保留无关启动项。

#### Scenario: 关闭便携程序自启动
- **WHEN** 用户关闭已启用的开关并保存
- **THEN** 仅移除属于当前程序的启动项。
