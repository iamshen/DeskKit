## ADDED Requirements

### Requirement: 短文件名查询

内置索引 SHALL 对不足三个字符的词执行字面子串匹配，保持文件名、路径排序和结果数量上限。

#### Scenario: 两字文件查询

- **WHEN** 用户键入两个汉字
- **THEN** 文件和目录结果使用最新已提交的索引记录。
