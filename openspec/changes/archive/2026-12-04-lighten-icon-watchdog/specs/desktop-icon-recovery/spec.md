## ADDED Requirements
### Requirement: 恢复守护轻量等待
DeskKit SHALL 在图标接管期间使用轻量进程监视已核验身份的宿主，并在异常退出时启动原有恢复流程。
#### Scenario: 同会话宿主退出
- **WHEN** 正常释放信号与宿主意外退出之一发生
- **THEN** 正常释放直接结束等待，意外退出调用依快照校验的恢复入口
