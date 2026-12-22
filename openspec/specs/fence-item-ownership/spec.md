# fence-item-ownership Specification

## Purpose

让用户在普通格子之间独立收纳桌面图标，保留原文件位置和跨会话的图标归属。解散收纳格后，原有文件继续从默认桌面或分类入口访问。

## Requirements

### Requirement: 普通格子独立收纳
DeskKit SHALL 让新普通格初始为空，跨格拖动只更新图标所属标签，不移动磁盘文件。
#### Scenario: 新建和拖入
- **WHEN** 从桌面格把图标拖到新建空格
- **THEN** 仅目标格显示，重启后保持，原文件路径不变
#### Scenario: 拖回与释放
- **WHEN** 拖回桌面或解散收纳格
- **THEN** 释放手动归属，图标可在默认位置找到
#### Scenario: 取消拖动
- **WHEN** 按 Esc 取消拖动或目标无效
- **THEN** 原归属保持
