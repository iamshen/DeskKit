# desktop-directory-catalog Specification

## Purpose

为 DeskKit 的桌面格子和诊断 CLI 提供用户桌面、公共桌面和映射目录的一级内容快照，并合并重复的文件系统变更以支持及时刷新。

## Requirements

### Requirement: 只读获取目录内容与变更

DeskKit SHALL 读取用户桌面、公共桌面和映射目录，并在 100–200 ms 内合并同一批目录监听事件，向消费者报告需要重读的根。

#### Scenario: 枚举桌面或映射目录

- **WHEN** 调用方查询 Windows 已知桌面目录或指定的映射目录
- **THEN** 返回按根区分的一级目录和文件，其原始绝对路径及属性可用，保留实际文件系统内容及设置

#### Scenario: 多个短时变更

- **WHEN** 监听中的根发生创建、删除、写入或重命名
- **THEN** 在防抖窗口合并通知，消费者可以重读受影响根并获得当前完整内容

#### Scenario: 可独立验收的 CLI

- **WHEN** 调用方通过 CLI 枚举或监听目录
- **THEN** 返回按根区分的初始 JSON 快照，以及监听期间更新的逐行 JSON 快照

### Requirement: 目录合并窗口边界验收
验收 SHALL 使用实际文件变化和目录快照核对临近合并窗口的事件。

#### Scenario: 第二次创建完成于 100 ms 以内
- **WHEN** 用单调时钟确认同一目录两次创建均在 100 ms 内完成
- **THEN** 记录第一份快照是否已包含两项以及后续批次数量
