# 修复网格选中名称横跨整行

提案名称（英文）：2026-12-22-fix-fence-selection-label

创建日期：2026-12-22

## Why
选中项丢失列坐标，名称背景覆盖同行文件。宽格子中点击非首列时，名称还会跳到整行左端，导致用户难以判断名称属于哪个图标。

## What Changes
网格名称按单元居中，长名称按列换行，保留列表布局。

## Capabilities
- align-fence-interactions

## Impact
Host 格子绘制及独立预览像素回归。
