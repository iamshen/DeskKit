# 修正规格归档后的用途说明

提案名称（英文）：`2026-12-04-fix-archived-spec-purpose`

创建日期：2026-12-04

## Why
归档新能力后 CLI 插入了用途占位符，导致正式规范严格校验失败。交付前需要校验归档结果，以保证后续 Agent 能直接读取有效基线。

## What Changes
补全 local-delivery 用途并更新模板与归档校验。

## Capabilities
local-delivery

## Impact
正式规格、spec 模板和交付流程。
