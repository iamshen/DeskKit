# 从桌面右键新建便签

提案名称：2026-12-04-add-desktop-note-verb
创建日期：2026-12-04

## Why
桌面空白处的 DeskKit 级联菜单尚缺 PRD §3.3 的新建桌面便签。现有托盘已能创建并打开原生便签。

## What Changes
在系统桌面级联菜单注册新建桌面便签，接入当前用户会话内的宿主动作。原有已启用且指向同一 DeskKit.exe 的注册更新动词清单。

## Capabilities
增加 desktop-background-menu 的新建桌面便签场景。

## Impact
Shell 用户级注册、宿主管道和便签窗口入口。
