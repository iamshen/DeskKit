# 发布前等待 Chocolatey 审核

提案名称（英文）：2026-12-22-wait-chocolatey-moderation

创建日期：2026-12-22

## Why
上一公测包尚在社区审核时连续提交会返回 403。列表接口可能隐藏待审版本，跳号或跨版本发布也需要识别最后一次实际提交。

## What Changes
单独排队 Chocolatey 作业，按标签查精确包状态，限时等待并验证异常分支。

## Capabilities
- package-channels

## Impact
仅影响发布流程、脚本、测试和说明，不更改安装包。
