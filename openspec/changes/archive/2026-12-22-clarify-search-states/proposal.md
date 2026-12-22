# 区分快捷搜索空状态和焦点

提案名称（英文）：`2026-12-22-clarify-search-states`

创建日期：2026-12-22

## Why

快捷搜索切换至最近文档时，如果本机没有记录，已展开的面板只留空白。深色背景上的系统灰色提示不易辨认，结果列表焦点也缺少独立标记。

## What Changes

保留单行空查询，在无记录的最近分组显示明确提示，按主题绘制可读输入提示，结果焦点独立于选中底色。

## Capabilities

- clarify-search-states

## Impact

QuickSearchWindow、快捷搜索冒烟测试
