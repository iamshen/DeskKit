# desktop-host-foundation Specification

## Purpose

为桌匣提供可安全接管并归还原生图标的 Windows 桌面宿主基座。程序通过本地管道报告真实窗口与层级，便于用户确认运行状态和诊断挂载失败。

## Requirements

### Requirement: 安全接管桌面
宿主 SHALL 在确认桌面层级与恢复机制可用后才接管图标。

#### Scenario: 宿主被强制终止
- **WHEN** 已接管桌面图标的宿主被强制终止
- **THEN** 独立恢复机制自动恢复接管前的图标状态

#### Scenario: 桌面层级无法确认
- **WHEN** 动态探测无法确认目标层
- **THEN** 保持系统桌面可用并报告挂载失败

### Requirement: 查询宿主健康状态
CLI SHALL 通过本地 IPC 验证当前窗口和层级。

#### Scenario: 健康宿主
- **WHEN** 用户执行 deskkit-cli --ping-host
- **THEN** 返回有效窗口和层级检查结果并以 0 退出

### Requirement: 桌面宿主按需进入 COM 单线程单元
DeskKit SHALL 由同一个桌面线程创建和派发自有窗口，并在需要 Windows 单线程 COM 功能时在使用线程内建立与释放对应作用域。

#### Scenario: 从格子打开系统目录选择器
- **WHEN** 用户在空闲后的桌面窗口打开系统目录选择器
- **THEN** 窗口线程可以正常进入 STA 并显示对话框，关闭后继续派发格子和托盘消息

### Requirement: 组件挂载层级验收读取原生列表状态
桌匣的层级验收 SHALL 同时核对 Explorer 原生图标列表自身的可见样式与轻办公组件相对 DefView 的兄弟顺序。

#### Scenario: 原生图标隐藏
- **WHEN** 便签、待办或月历嵌入桌面且原生列表隐藏
- **THEN** 验收检查组件位于 DefView 之上，列表可见时检查组件位于 DefView 之下。
