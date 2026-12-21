# 免登录桌面体验与升级保护

提案名称（英文）：`2026-12-21-align-local-desktop`

创建日期：2026-12-21

## Why

本地使用是所有子案的共同验收条件。当前 DeskKit 已有 SQLite、便签、待办、日历及本地同步。参考图 1、33、42 出现网盘或登录限制，照搬会让现有能力退化。

## What Changes

首次启动直接显示本地桌面。设置中心按常用、整理、搜索、关于组织，保留现有高级设置、可访问名称和快捷键。最近列表使用本地最近文件，团队网盘位置由用户自选的本地或已挂载文件夹承担，未配置时不留空卡。

## Capabilities

- `align-local-desktop`：免登录桌面体验与升级保护

## Impact

Core、App、Widgets、Search 和升级测试。Windows 登录自启与产品账户无关。

[调研与实施顺序](design.md)

- 桌面空白处首次右键显示桌匣（2026-12-21-integrate-desktop-primary-menu，单独验收）
- [低不透明度格子与右侧布局](../2026-12-21-align-fence-appearance/proposal.md)
- [格子分类、工具栏与映射交互](../2026-12-21-align-fence-interactions/proposal.md)
- [本地日历、便签与待办联动](../2026-12-21-align-local-widgets/proposal.md)
- [轻量快捷搜索与本地最近列表](../2026-12-21-align-local-search/proposal.md)
