## ADDED Requirements

### Requirement: Chocolatey 审核等待
Chocolatey 发布作业 SHALL 串行检查最近已提交的公测包，等待其离开审核队列后才上传，其他渠道独立执行。

#### Scenario: 上一包仍在审核
- **WHEN** 最近已提交版本处于 Submitted，即使中间存在未上传的标签
- **THEN** 定时复查，转为 Approved 或 Exempted 后继续，超时或持续查询失败时不得上传

#### Scenario: 重跑和首次发布
- **WHEN** 目标已提交或尚无历史包
- **THEN** 已提交目标不重复上传，首次发布无需等待
