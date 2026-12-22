# theme-update-prompts Specification

## Purpose

统一更新提示的系统主题，让用户能核对原生界面中的操作与反馈。

## Requirements

### Requirement: 统一更新提示的系统主题

独立更新进程必须（MUST）使用与主程序一致的系统公共控件主题和 DPI 声明，检查失败提供警告语义。

#### Scenario: 从原生入口核对

- **WHEN** 从托盘打开检查更新，分别观察断网和新版本确认，取消下载。
- **THEN** 独立更新进程必须（MUST）使用与主程序一致的系统公共控件主题和 DPI 声明，检查失败提供警告语义。
