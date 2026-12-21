# fence-file-context-menu Specification

## Purpose

让用户在桌面格子内直接使用 Windows Explorer 文件菜单及本机已安装的扩展，保留原生菜单提供的动态命令和键盘操作。

## Requirements

### Requirement: 格子文件原生菜单

桌匣 SHALL 通过选中文件或文件夹的 Shell 对象显示并执行原生上下文菜单命令。

#### Scenario: 打开格子文件菜单
- **WHEN** 用户右键文件项，或使用键盘为选中文件唤出菜单
- **THEN** 显示该文件的 `IContextMenu` 内容，转发 Shell 扩展所需的菜单消息

#### Scenario: 格内空白
- **WHEN** 用户右键格内空白
- **THEN** 显示当前格子的原生菜单，文件项及桌面空白仍分别使用原生 Shell 菜单与桌面菜单。

#### Scenario: 执行或取消菜单
- **WHEN** 用户选择一条原生菜单命令，或关闭菜单
- **THEN** 仅在已选择命令时按 Shell 分配的偏移调用 `InvokeCommand`

### Requirement: 文件菜单生命周期验证

菜单隔离方案 SHALL 在替换宿主入口前验证命令执行后的资源寿命。

#### Scenario: 菜单命令返回

- **WHEN** 原生动词已返回而用户仍在使用其结果
- **THEN** 保留属性窗口与复制、剪切等命令的使用能力，并核算尚存的所有进程
