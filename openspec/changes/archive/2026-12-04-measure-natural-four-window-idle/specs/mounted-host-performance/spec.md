## ADDED Requirements
### Requirement: 四窗自然静置观测
安装验收探针 SHALL 保留五秒标准读数，在延长观测期间维持四窗可见。
#### Scenario: 正常退出与强杀
- **WHEN** 在隔离 Windows 会话中对同一 MSI 分别运行正常退出和强杀轮次
- **THEN** 记录各轮宿主与守护进程驻留变化并验证桌面恢复
