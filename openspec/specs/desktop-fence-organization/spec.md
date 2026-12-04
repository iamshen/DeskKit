# desktop-fence-organization Specification

## Purpose

用户可从托盘应用整理规则，将桌面条目显示在对应的分类格子。重复整理保留分类标签与布局，新增文件依自动归类设置处理，文件内容和路径保持完整。

## Requirements

### Requirement: 托盘整理桌面
DeskKit SHALL 从托盘将桌面条目按当前规则归入标准及自定义分类格子，保持源文件完整。
#### Scenario: 首次整理与重复应用
- **WHEN** 用户对同一桌面执行整理
- **THEN** 每个分类来源只出现一次，映射目录与既有布局保留
#### Scenario: 目录新增文件
- **WHEN** 自动归类启用且桌面出现新文件
- **THEN** 对应分类格子的监听更新只显示符合规则的文件
