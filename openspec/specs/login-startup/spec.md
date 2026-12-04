# login-startup Specification

## Purpose

允许用户从按需创建的设置中心配置当前 Windows 用户登录时启动桌匣，保存包含空格的程序完整路径，并在取消设置或移除注册时保留其他启动项。

## Requirements

### Requirement: 配置当前用户登录启动
DeskKit SHALL 按用户在设置窗口保存的选择注册或移除当前安装的登录启动项，支持含空格路径，并保留无关启动项。

#### Scenario: 关闭便携程序自启动
- **WHEN** 用户关闭已启用的开关并保存
- **THEN** 仅移除属于当前程序的启动项。
