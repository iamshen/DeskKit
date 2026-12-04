## ADDED Requirements

### Requirement: 桌面宿主按需进入 COM 单线程单元
DeskKit SHALL 由同一个桌面线程创建和派发自有窗口，并在需要 Windows 单线程 COM 功能时在使用线程内建立与释放对应作用域。

#### Scenario: 从格子打开系统目录选择器
- **WHEN** 用户在空闲后的桌面窗口打开系统目录选择器
- **THEN** 窗口线程可以正常进入 STA 并显示对话框，关闭后继续派发格子和托盘消息
