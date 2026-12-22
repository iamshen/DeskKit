## 1. 开源与申请材料

- [x] 1.1 核对 MIT 原文、归属、隐私行为、依赖及英文申请材料。
- [x] 1.2 校验首页和新发布说明链接、工作流、OpenSpec 和差异。

- [x] 1.3 验证三个分发清单和 nupkg 许可。

## 完成记录

- Windows x64 / PowerShell。git shortlog -sn HEAD 单一作者 iamshen，gh repo view 为 PUBLIC，gh api licenses/mit 替换年份和署名后全文匹配。按 SignPath 条款、BetaUpdater、Program 和 NuGet nuspec 核对申请材料。公开版本查到 beta.2，本地 beta.3 仅为测试输入。
- openspec validate 2026-12-22-prepare-signpath --strict、actionlint .github/workflows/build-test.yml、Python 相对链接检查、git diff --check 均退出 0。gh release create --help 支持合并自定义说明和自动说明。
- 本地复制同轮 beta.3 MSI、ZIP、SHA256SUMS，pwsh 执行 scripts/package-channels.ps1 和 tests/smoke/package-channels.ps1，参数 -Tag v1.0.22-beta.3。Chocolatey 2.5.1 生成 nupkg，WinGet 清单验证成功，PASS: v1.0.22-beta.3 WinGet, Scoop, Chocolatey metadata and package contents，退出 0。未上传。
- 解压样包，三份 EXE 均 NotSigned，CLI 产品名 deskkit-cli，Guard 产品名和版本为空。未改产品二进制，无需重新发布 AOT。未核验账户 MFA、外部审批、实际签名和线上发布页。材料包含拟议角色和待确认项。
- 归档后 openspec validate --all --strict 退出 0，122 passed, 0 failed。
