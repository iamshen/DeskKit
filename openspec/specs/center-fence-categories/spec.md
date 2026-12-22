# center-fence-categories Specification

## Purpose

在普通桌面格的标题栏与分类栏之间保持均衡留白，让分类文字在选中和未选中时均清晰可读，并保持原有操作区域。

## Requirements

### Requirement: 分类栏垂直对齐
DeskKit SHALL 在下划线上方可用高度内垂直居中分类文字。

#### Scenario: 切换分类
- **WHEN** 用户点击不同分类
- **THEN** 文字基线稳定，与标题背景边界和下划线均有留白
