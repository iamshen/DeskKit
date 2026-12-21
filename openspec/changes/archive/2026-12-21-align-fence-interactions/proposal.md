# 格子分类、工具栏与映射交互

提案名称（英文）：`2026-12-21-align-fence-interactions`

创建日期：2026-12-21

## Why

图 8–21 和 37–43 在标题、分类栏和内容区分别提供操作。DeskKit 已有标签、映射、排序和系统文件菜单。

## What Changes

在整理视图增加文档、文件夹、图片、其他四类筛选，列表显示日期和时间分组。标题悬停或键盘聚焦显示锁定、视图、更多，映射格提供格内搜索。

## Capabilities

- `align-fence-interactions`：格子分类、工具栏与映射交互

## Impact

Host 格子渲染与命中、App/FenceMenu 和 FenceSession。分类采用视图，保留现有映射标签和自定义规则。

关联提案 `2026-12-21-align-local-desktop`。
