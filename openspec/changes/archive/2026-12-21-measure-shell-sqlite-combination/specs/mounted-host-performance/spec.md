## ADDED Requirements

### Requirement: Shell 短绑定与同源 SQLite 组合测量
组合测量 SHALL 固定宿主、守护与 CLI，以同源 SQLite 编译变体作为唯一载荷差异，按实际安装进程合计工作集。

#### Scenario: 交错安装
- **WHEN** 两种载荷按正序及反序实际安装并挂载
- **THEN** 逐轮报告四窗和菜单关闭后的工作集、冷启动、真实像素刷新与桌面恢复
