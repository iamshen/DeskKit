# shell-file-drag Specification

## Purpose

格子中的文件在鼠标越过系统拖动阈值后以标准 Windows Shell 数据对象交给外部目标。文件路径使用 Unicode，取消拖放应保留源文件和原有格子布局。

## Requirements

### Requirement: 原生文件拖出
DeskKit SHALL 为格子中的真实文件提供标准 OLE 文件拖放，支持外部目标读取 CF_HDROP 路径。
#### Scenario: 拖入外部目标
- **WHEN** 用户从格子内文件开始拖动并在接受文件的目标释放
- **THEN** 目标可读取实际文件路径，取消操作保留原文件及格子布局
