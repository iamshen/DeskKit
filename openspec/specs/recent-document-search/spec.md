# recent-document-search Specification

## Purpose

让用户从桌匣快捷搜索查阅最近使用的办公文档，将系统 Recent 和桌匣已打开的路径合并，并复用系统 Shell 打开和定位原文档。

## Requirements

### Requirement: 在快捷搜索中读取最近文档

桌匣 SHALL 合并可用的系统 Recent 文档和桌匣文档记录，并按最近时间展示去重的本地原始路径。

#### Scenario: 浏览或筛选最近文档
- **WHEN** 用户打开搜索并进入最近文档分组
- **THEN** 面板默认显示最近文档，输入时过滤结果，路径操作针对原文档

### Requirement: 限制最近文档读取驻留

DeskKit SHALL 在短生命周期进程中读取系统 Recent 链接，保持主宿主的最近历史合并、顺序和去重，并在搜索关闭后取消未完成的读取。

#### Scenario: 系统读取不可用

- **WHEN** 系统 Recent 读取失败或者超时
- **THEN** 仍可从相同搜索入口获得 DeskKit 的本地最近记录

### Requirement: 最近文档读取的管道生命周期
DeskKit SHALL 在每次 Recent 读取请求结束时释放宿主的重定向输入和输出管道。

#### Scenario: 重复查询和结束读取
- **WHEN** 搜索窗口多次打开关闭，前一读取完成、失败、超时或取消
- **THEN** 前一读取器的管道不随轮次在宿主保留，系统 Recent 与本地历史仍按原规则合并。

### Requirement: 系统最近文档输出编码

读取器 SHALL 保持 UTF-8 JSON 协议和原始路径。

#### Scenario: 无控制台程序读取 Unicode 路径

- **WHEN** 读取系统 Recent 中含非 ASCII 字符的快捷方式目标
- **THEN** 搜索返回完整目标，重复读取不遗留额外管道

### Requirement: 快捷搜索句柄趋势

分析重复查询的句柄增长时 SHALL 区分句柄类型并保留长期采样。

#### Scenario: 连续关闭搜索

- **WHEN** 逐次取得搜索结果并关闭窗口
- **THEN** 在同一宿主内报告多轮句柄类型计数、管道增量及静置结果
