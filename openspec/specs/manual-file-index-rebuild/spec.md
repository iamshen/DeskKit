# manual-file-index-rebuild Specification

## Purpose

允许用户从设置中心根据已保存的本地目录完整重建文件搜索缓存，在旧缓存损坏或需要重新生成时恢复可用的内置搜索。

## Requirements

### Requirement: 手动重建本地文件缓存

桌匣 SHALL 提供可手动触发的本地文件索引重建，显示完成状态，并在新索引完整后替换现有缓存。

#### Scenario: 从设置中心重建
- **WHEN** 用户点击重建本地索引
- **THEN** 桌匣在后台按已保存目录重建，成功后下一次内置查询能使用新索引

#### Scenario: 重建取消或失败
- **WHEN** 重建在提交前被取消或遇到错误
- **THEN** 旧缓存保留，临时索引清理，用户可重试
