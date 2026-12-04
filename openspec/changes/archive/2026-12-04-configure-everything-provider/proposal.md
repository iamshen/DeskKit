# 从设置中心选择是否优先使用 Everything

提案名称（英文）：`2026-12-04-configure-everything-provider`

创建日期：2026-12-04

## Why

完成 PRD §3.5 的 Everything 优先联动开关，让用户选择文件搜索的数据来源，并让选择在同一会话和重启后都生效。

## What Changes

在设置中心的快捷搜索区新增复选框。保存后下一次打开搜索应用新偏好，同一搜索设置组中的修改合并写入。

## Capabilities

新增 `everything-provider-settings`，复用现有 Everything IPC 及本地 FTS5。

## Impact

涉及 App 设置和搜索会话。手动重建索引另案实施。
