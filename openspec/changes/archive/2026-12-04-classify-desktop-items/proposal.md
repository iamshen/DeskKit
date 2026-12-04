# 按规则预览桌面归类
提案名称：2026-12-04-classify-desktop-items
创建日期：2026-12-04
## Why
桌面目录往往同时包含文档、设计文件、工程、软件与快捷方式。用户需要能预览每项的目标格子，配置排除项和规则优先级，并在文件不搬动的前提下验证规则。
## What Changes
Core 读取 rules.json v2，以确定性顺序匹配扩展名、通配符和目录条件，交付五类默认目标与只读预览入口。规则结果供后续实际格子使用。
## Capabilities
desktop-classification
## Impact
Core、Cli 与隔离测试，文件和用户布局不被移动或修改。
