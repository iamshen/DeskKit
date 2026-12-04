## MODIFIED Requirements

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
