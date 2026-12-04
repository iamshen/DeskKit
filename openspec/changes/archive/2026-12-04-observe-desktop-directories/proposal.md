# 枚举与监听桌面和映射目录

提案名称（英文）：`2026-12-04-observe-desktop-directories`

创建日期：2026-12-04

## Why

M2 格子需要当前用户桌面、公共桌面和映射目录的现有内容，以及合并短时间变化后的重读通知。统一的数据入口也让诊断工具可以单独验证内容与刷新时机。

## What Changes

建立 Core 的目录数据类型和 Shell 的只读目录枚举及监听接口。CLI 使用同一接口，输出按根区分的目录快照和变更快照。

## Capabilities

新增 `desktop-directory-catalog`。

## Impact

涉及 Core、Shell、Cli 和临时目录冒烟。格子布局、渲染和文件移动由各自子案交付。
