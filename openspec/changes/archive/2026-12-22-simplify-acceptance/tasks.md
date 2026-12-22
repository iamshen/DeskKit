## 1. 统一验收规则

- [x] 1.1 核对 AGENTS.md、OpenSpec README、project.md、local-delivery 和任务模板，确认用户授权边界一致。
- [x] 1.2 验证 schema 和任务指令解析，复核差异范围，确保进行中任务未变。

## 完成记录

- Windows / PowerShell 下，openspec validate 2026-12-22-simplify-acceptance --strict、openspec schema validate spec-delivery 和 openspec instructions tasks --change 2026-12-22-simplify-acceptance 均退出 0。生成内容包含用户明确要求的限制、验收操作和观察结果。
- git diff --check 退出 0。复核工程准则、交付流程、项目说明及模板，仅调整后续任务规则，无产品代码、测试文件和其他任务清单变更。
- 归档后 openspec validate --all --strict 退出 0，124 项通过，0 项失败。
