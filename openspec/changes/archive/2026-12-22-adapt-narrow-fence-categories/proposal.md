# 适配窄窗格子分类栏

提案名称（英文）：`2026-12-22-adapt-narrow-fence-categories`

创建日期：2026-12-22

## Why
五分类的等分布局在窄窗会将两三字的分类裁成不明确的单字或省略号。格子支持最窄 92 DIP，分类仍须完整可辨、可访问和可操作。

## What Changes
- 宽度足够时维持现有五分类栏及选中下划线。
- 五项不足以显示完整名称时，使用同高的当前分类与原生弹出选择菜单，包含五个完整标签和当前选中的勾选标记。
- 鼠标、键盘与可访问名称继续表达相同的分类语义。

## Capabilities
### Modified Capabilities
- center-fence-categories

## Impact
Host 分类栏绘制、原生按钮与隔离分类冒烟。
