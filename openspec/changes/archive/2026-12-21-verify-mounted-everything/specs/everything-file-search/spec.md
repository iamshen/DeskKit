## ADDED Requirements

### Requirement: 正式宿主搜索验证
搜索验证 SHALL 区分便携宿主和隔离预览的缓存根。

#### Scenario: 无参数便携启动
- **WHEN** 运行真实 Everything 并从热键消息打开搜索
- **THEN** 唯一临时文件命中且不存在的文件返回空，便携缓存未创建降级索引
