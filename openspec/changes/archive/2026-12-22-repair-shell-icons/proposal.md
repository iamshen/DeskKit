# DeskKit 系统图标修复

## Why
安装后主程序有应用资源，已启用的经典菜单没有配置图标。旧注册只检查命令列表，导致重启后仍然无法补全图标，影响产品识别。

## What Changes
注册时声明图标，核查现有菜单的标题和图标，保留禁用状态和外部注册。

## Capabilities
- repair-shell-icons

## Impact
Shell 和隔离注册测试。
