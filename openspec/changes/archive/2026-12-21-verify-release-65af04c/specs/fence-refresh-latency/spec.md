## ADDED Requirements

### Requirement: 正式包滚动缓存验收
正式发布验收 SHALL 使用交付包的可执行文件验证格子滚动图标复用。

#### Scenario: 正式包冷滚动后返回
- **WHEN** 首次滚动触发图标读取且读取进程已经退出
- **THEN** 回滚至缓存范围内的原视口时验证相同像素与读取进程状态
