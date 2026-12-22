## 1. 交付

- [x] 1.1 更新第八次公测下载入口
- [x] 1.2 检查 README 中的版本、文件名、两条直链和发布脚本版本验证。

## 证据

- 发布前远端最高版本 v1.0.22-beta.7。README 中公测标识和两处直链一致，脚本断言两个文件名和目标标签通过。
- pwsh -NoProfile -File scripts/release.ps1 -Tag v1.0.22-beta.8 -ValidateOnly 退出 0。scripts/checks/wait-chocolatey.ps1 输出 PASS。Release 构建和应用 AOT 见同期列表控件提案。
- 发布提交的 SHA、工作流结果和两个下载哈希需在标签触发构建后核对，在交付信息中列出。
