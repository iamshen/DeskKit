# 区分安装态原生输入的驻留成本

提案名称：2026-12-04-isolate-input-focus-residency
创建日期：2026-12-04

## Why
正式安装便签首次激活和输入使系统映像增加约 2.38 MB。应分离创建、显示、焦点及输入，并更换首个编辑控件，确认共享 Windows 输入成本和窗口可回收的私有资源。

## What Changes
增加只在隔离 Windows Sandbox 跑的正常安装入口对照。继续使用真实编辑控件、真实输入和同一恢复守护，记录顺序差和关闭后页。

## Capabilities
- widget-residency

## Impact
关联 [安装逐窗归因](../2026-12-04-attribute-installed-window-pages/delivery.md)。不改变产品。
