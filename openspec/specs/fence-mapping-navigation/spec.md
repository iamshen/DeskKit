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

### Requirement: 映射格接收标准 OLE 文件拖放
DeskKit SHALL 为可用的映射格窗口注册标准 OLE 拖放目标，并将拖放交给当前浏览目录的 Windows Shell 文件夹目标。

#### Scenario: 将外部文件拖入当前映射子目录
- **WHEN** 用户在映射格中浏览子目录并在展开的格子上完成外部文件拖放
- **THEN** Windows Shell 接收原始数据对象与修饰键，目标为当前子目录，目录监听更新格子

#### Scenario: 目标不可用或操作取消
- **WHEN** 拖放取消，或拖动期间窗口失效、目标更改或卷帘收起
- **THEN** 原目标不会接收本次放下，操作保留原文件

#### Scenario: Explorer 拖入同名文件
- **WHEN** 用户从 Explorer 拖入与映射目录现有文件同名的文件
- **THEN** Windows Shell 处理文件冲突，用户取消后本机两端文件保持各自内容

### Requirement: 映射格拖放目标注册开销

映射格 SHALL 保持标准 Windows OLE 接收及 Shell 原生传输，并能用同一可见布局比较注册后的原始工作集。

#### Scenario: 可见映射格接受标准 Shell 文件

- **WHEN** 映射格作为 OLE 目标注册，用户拷贝或移动 Shell 文件
- **THEN** Windows 原生处理该操作，取消、隐藏或失效后按仍有效的注册状态处理并释放原目标
