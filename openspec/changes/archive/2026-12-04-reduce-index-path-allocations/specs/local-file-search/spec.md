## ADDED Requirements

### Requirement: 本地索引扫描排除缓存目录
DeskKit SHALL 在递归索引时保留缓存目录之外的同名对象，避免为普通条目重复构造完整路径。

#### Scenario: 缓存位于用户选定索引根之内
- **WHEN** 文件夹树内存在索引缓存和另一个同名目录
- **THEN** 跳过缓存及其内容，收录其他同名目录及其中的普通文件。
