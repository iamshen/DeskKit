## 1. 统一设计指南

- [x] 1.1 执行 openspec validate 并对照 PRD、正式规格与绘制代码编写 DESIGN.md。
- [x] 1.2 从令牌页核对入口、相对链接、六类界面及验收清单，审阅差异。

## 完成记录

- Windows / PowerShell，基线 464ac26。openspec validate 2026-12-22-document-ui-design --strict 退出 0，结果 is valid。
- 从令牌页进入 DESIGN.md，以 PowerShell Test-Path 检查两份文档的相对链接，20 处均存在。六类界面、键盘、缩放与可访问名称检查退出 0。git diff --check 退出 0。
- 对照 FenceTokens、FenceDrawing、FenceHeaderActions 和 QuickSearchRenderer 核对几何。SettingsCenter.Pages 的四个顶层页面及两个子页与 Requirements 一致，修正过时的 Purpose。纯文档改动，未运行产品或截取界面。
- 归档后首次全量校验发现 Purpose 过短，补充复验用途后 openspec validate --all --strict 退出 0，124/124 通过。
