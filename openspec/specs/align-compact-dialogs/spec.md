# align-compact-dialogs Specification

## Purpose

为格子、便签、清单、显示器选择和倒数日提供一致的操作区布局，让用户切换原生弹窗后仍能在熟悉的位置找到主操作、取消和恢复选项。

## Requirements

### Requirement: 对齐原生短表单

格子重命名、格内搜索、两类不透明度、显示器、倒数日和清单短表单必须（MUST）使用 46×16 DLU 主次按钮，间隔 5 DLU，右下各留 8 DLU。

#### Scenario: 从原生入口核对

- **WHEN** 核对同一 DPI 下的十个入口，检查下拉框、百分比和末行按钮。
- **THEN** 格子重命名、格内搜索、两类不透明度、显示器、倒数日和清单短表单必须（MUST）使用 46×16 DLU 主次按钮，间隔 5 DLU，右下各留 8 DLU。
