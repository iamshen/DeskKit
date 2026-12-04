# 验证 Explorer 拖入映射格

提案名称（英文）：2026-12-04-verify-explorer-drop-into-fence

创建日期：2026-12-04

## Why

既有测试直接调用标准 OLE 目标。M3 3.8 仍需要覆盖从 Explorer 使用 Windows 鼠标输入拖入正常桌面格子的链路。

## What Changes

新增隔离来宾验收，从 Explorer 临时文件目录拖入当前映射子目录，校验复制、移动、原生冲突处理及取消。

## Capabilities

补充 fence-mapping-navigation 的 Explorer 入站验收场景。

## Impact

仅影响本地隔离验收与 M3 证据。
