# 统一更新提示的系统主题

日期 2026-12-22

## Why

同一沙盒中更新窗口出现经典方形按钮和位图图标。

## What Changes

独立更新进程必须（MUST）使用与主程序一致的系统公共控件主题和 DPI 声明，检查失败提供警告语义。

## Capabilities

### New Capabilities

- `theme-update-prompts` 统一更新提示的系统主题

## Impact

CLI 复用现有应用清单，保留原生提示，升级确认默认否。
