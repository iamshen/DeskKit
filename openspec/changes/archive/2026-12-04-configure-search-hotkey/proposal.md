# 2026-12-04 配置快捷搜索热键

## Why
用户可能已有使用 Alt+X 的应用，需要从设置窗口指定合适的组合键，同时避免冲突导致原有快捷搜索入口丢失。

## What Changes
使用现有 layout.json 的 theme.search_hotkey，设置保存时先注册新组合，再持久化并释放旧组合。

## Capabilities
- search-hotkey

## Impact
Core 布局、App 设置及托盘、隔离 Windows 冒烟。
