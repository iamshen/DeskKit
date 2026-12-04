# 透传格子文件的原生右键菜单

提案名称（英文）：`2026-12-04-forward-file-context-menu`

创建日期：2026-12-04

## Why

格子内文件和文件夹需要提供 Windows Shell 管理的操作，包括属性、发送到和已安装的第三方扩展，同时保留格子标题栏现有的布局菜单。

## What Changes

在文件项的屏幕位置显示其原生 `IContextMenu`，转交其动态子菜单和自绘消息，并由该接口执行所选命令。支持键盘为选中文件调出菜单。

## Capabilities

新增 `fence-file-context-menu`。

## Impact

涉及 Host 文件命中、App 格子会话接线、Shell 原生菜单与隔离预览测试。桌面空白菜单与 OLE 拖放由其他 M3 子案实施。
