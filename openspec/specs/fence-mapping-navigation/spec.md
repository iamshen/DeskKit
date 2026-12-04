# fence-mapping-navigation Specification

## Purpose

让 DeskKit 用户在桌面创建普通格子或映射现有目录，直接浏览并打开其中内容，同时把布局管理与磁盘文件生命周期分开。

## Requirements

### Requirement: 新建并使用普通格子和映射格子

DeskKit SHALL 提供新建普通格子、用 Windows 选择目录创建映射格子、格子内导航以及取消映射的入口。

#### Scenario: 新建格子或映射目录

- **WHEN** 用户执行新建命令，或选择文件系统目录并确认创建映射
- **THEN** 布局新增格子并显示在桌面，映射格子显示源目录内容，取消文件夹选择保留现有布局

#### Scenario: 双击与返回

- **WHEN** 用户双击文件或子目录，或在子目录中执行返回
- **THEN** Windows 用系统关联打开文件，DeskKit 在格子内进入子目录或返回上一级，并更新可用的目录内容

#### Scenario: 取消映射

- **WHEN** 用户确认取消指定格子的映射
- **THEN** 格子从布局移除，其他格子、源目录及其文件保持原样
