## ADDED Requirements

### Requirement: 启动时按会话筛选桌面冲突候选

DeskKit SHALL 优先筛选当前会话的已知桌面冲突进程及 Explorer，再按现有规则确认产品身份。进程快照或会话查询失效时 SHALL 继续执行既有扫描。

#### Scenario: 启动时运行多个无关进程
- **WHEN** 启用冲突检测且存在无关进程
- **THEN** 无关进程无需构建托管元数据，受支持产品与 Explorer 仍接受原有身份识别
