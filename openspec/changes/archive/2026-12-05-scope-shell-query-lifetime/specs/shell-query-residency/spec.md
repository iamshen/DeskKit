## ADDED Requirements

### Requirement: Shell 短调用驻留验证

已知目录与桌面图标设置在正常入口中使用 Windows 原生 API。对照 SHALL 保留路径重定向、真实图标恢复及原生 Shell 操作。

#### Scenario: 正常四窗与 Shell 操作后再次静置

- **WHEN** 两个同源版本从安装入口打开四窗并执行标准原生 Shell 操作
- **THEN** 分阶段记录宿主和守护的工作集、Shell 模块、冷启动、原生像素与图标恢复
