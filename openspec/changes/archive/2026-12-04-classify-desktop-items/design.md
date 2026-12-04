## Context
正式 schema 位于 openspec/specs/data-schemas.md。匹配只依赖条目的名称和文件属性，分类结果是格子关联。
## Decisions
先处理排除项，优先级从小到大，相同优先级按配置顺序。文件名模式采用 Windows 不区分大小写的简单通配符。未设置自定义规则时提供五类候选，完整无匹配项落入标准类别，排除项保持格外。
## Risks / Trade-offs
拒绝无法理解的条件以避免悄悄改变整理结果，通过 Native AOT CLI 在临时文件和目录上验收。
