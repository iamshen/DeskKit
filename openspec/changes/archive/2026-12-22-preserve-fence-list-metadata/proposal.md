# 保留紧凑列表选中项的日期时间

提案名称（英文）：`2026-12-22-preserve-fence-list-metadata`

创建日期：2026-12-22

## Why
紧凑列表在选中任何项目时跳过该行的日期和时间。若选中日期组的第一项，整组日期也会消失；长名展开占用日期列。

## What Changes
- 维持列表列布局及日期分组。选中项目时仍绘制右侧日期和时间，长名称在名称列内展开。
- 同一数据、焦点和指针下逐行比较元数据区域，检查短名和长名。

## Capabilities
### Modified Capabilities
- align-fence-interactions

## Impact
FenceDrawing.cs、隔离列表冒烟。
