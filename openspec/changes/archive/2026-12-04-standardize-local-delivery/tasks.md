## 1. 治理规则与模板

- [x] 1.1 校验 AGENTS.md、openspec/README.md、config.yaml 及五份模板。执行 openspec schema validate spec-delivery 和本案 strict 校验，确保 CLI 能按五件套识别交付状态。

## 完成记录

独立验收：openspec schema validate spec-delivery 返回 Schema 'spec-delivery' is valid；openspec validate --all --strict 返回 2 passed / 0 failed；openspec status --change 2026-12-04-standardize-local-delivery 返回 5/5 artifacts complete。主控核对 CLI 的 delivery 模板与本地交付范围。
