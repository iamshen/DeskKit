# fix-milestone-feedback Specification

## Purpose

修正倒数日输入反馈，让用户能核对原生界面中的操作与反馈。

## Requirements

### Requirement: 修正倒数日输入反馈

倒数日保存时必须（MUST）保留输入，按名称、日期顺序定位首个无效字段，显示可操作的中文提示并选中待改内容。

#### Scenario: 从原生入口核对

- **WHEN** 从月历打开倒数日，分别提交空名和不存在的日期。
- **THEN** 倒数日保存时必须（MUST）保留输入，按名称、日期顺序定位首个无效字段，显示可操作的中文提示并选中待改内容。
