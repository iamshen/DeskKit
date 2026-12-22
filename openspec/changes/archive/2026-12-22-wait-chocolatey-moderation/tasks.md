## 1. 发布控制
- [x] 1.1 Chocolatey 独立排队，等待步骤限时 120 分钟。actionlint 1.7.12 仅报告尚未识别 GitHub 官方支持的 queue: max，单独排除此规则后退出 0。依据 https://docs.github.com/en/actions/how-tos/write-workflows/choose-when-workflows-run/control-workflow-concurrency
- [x] 1.2 Windows PowerShell Core，pwsh -NoProfile -File tests/smoke/wait-chocolatey.ps1 退出 0。社区精确查询 beta07 为 Submitted，目标 beta07 返回 False，模拟下一标签 beta.8 命中 beta07 并请求等待 120 秒，拦截休眠后结束。未上传测试包。
