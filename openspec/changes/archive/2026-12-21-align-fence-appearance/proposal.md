# 低不透明度格子与右侧布局

提案名称（英文）：`2026-12-21-align-fence-appearance`

创建日期：2026-12-21

## Why

现有浅色格子为 70% 不透明雾白，深色为 62% 不透明曜黑。参考图 47–56 的默认格子能明显透出壁纸。

## What Changes

增加桌面风格预设及七色选择。默认灰黑低不透明度，白字轻阴影，弱边框、平直角，标题略深。首次使用从右侧工作区排列，已有位置不变。

## Capabilities

- `align-fence-appearance`：低不透明度格子与右侧布局

## Impact

Host/Rendering、App/FenceSession、外观设置、PRD §3.6 和 design-tokens.md，需先同步设计基线。

关联提案 `2026-12-21-align-local-desktop`。
