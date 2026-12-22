# 简化设置中心导航与操作分组

提案名称（英文）：`2026-12-22-simplify-settings-layout`

创建日期：2026-12-22

## Why

常用页把退出放在备份和子页入口之间，用户查找外观和组件时容易误选退出。原生导航已显示选中页名，顶层内容仍重复页名并占用首行。

## What Changes

顶层直接显示内容，子页保留名称，保留导航的读屏名称。将偏好、子页、数据备份分组，并把退出与保存取消分开。

## Capabilities

- simplify-settings-layout

## Impact

SettingsCenter.Pages.cs、settings-navigation.py 和 DESIGN.md
