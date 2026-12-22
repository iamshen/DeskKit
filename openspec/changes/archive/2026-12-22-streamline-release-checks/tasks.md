## 1. 发布流程解耦

- [x] 1.1 移除 tests、解决方案引用和测试专用授权，更新 scripts、工作流、文档和根忽略规则。
- [x] 1.2 执行 Release 编译、本地公测打包、渠道与签名输入检查，核对产物和调用路径。

## 完成记录

- Windows x64 独立工作树，删除 tests 后 dotnet build -c Release 退出 0，0 警告 0 错误。git grep 核对解决方案、产品、工作流、脚本和构建文档，无旧测试路径。git check-ignore 命中 /artifacts/，保留既有文件。
- scripts/release.ps1 -Tag v0.0.0-beta.1 退出 0，Native AOT、图标及版本检查通过，WiX 4.0.6 生成 MSI，ZIP 8042167 字节。两项 SHA256SUMS 均独立复核通过。
- 同标签执行 scripts/package-channels.ps1 和 scripts/checks/package-channels.ps1 均退出 0。WinGet 1.30.320 清单验证成功，Scoop、Chocolatey 2.5.1 包内容通过。scripts/checks/wait-chocolatey.ps1 离线审核检查退出 0。
- 同标签加 -SigningDirectory publish/rehearsal 并指定 SDK 和演练发布者，随后 scripts/checks/signing-inputs.ps1 退出 0，6 个输入、元数据、拒绝未签名响应和 MSI 清理 DLL 检查通过。
- openspec validate 2026-12-22-streamline-release-checks --strict 和 openspec schema validate spec-delivery 退出 0。actionlint 1.7.12 原版与本版均仅报告不识别 queue: max（退出 1）。按 GitHub 工作流语法核对该配置，排除此单项后退出 0。未推送、签名或公开发布。
- 归档后 openspec validate --all --strict 退出 0，129 项通过。
