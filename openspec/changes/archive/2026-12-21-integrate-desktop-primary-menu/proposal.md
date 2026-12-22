# 桌面空白处首次右键显示桌匣

提案名称（英文）：`2026-12-21-integrate-desktop-primary-menu`

创建日期：2026-12-21

## Why

当前 DesktopMenuRegistration.cs 仅注册经典级联。截图 2、3 的目标是首次右键即可发现，不能靠用户先展开“显示更多选项”。

## What Changes

安装版首次安装默认启用，保留明确关闭。一级显示“桌匣”，常用命令按新建格子、便签、映射、最近、整理、搜索、日历、设置和退出分组。复用现有命令邮箱。

## Capabilities

- `integrate-desktop-primary-menu`：桌面空白处首次右键显示桌匣

## Impact

Shell、App、每用户安装和卸载。便携版保持显式启用，不静默注册包。

[共同约束与参考图分析](../2026-12-21-align-local-desktop/design.md)
