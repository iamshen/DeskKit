## 1. 首次发布
- [x] 1.1 发布公测版，核对公开下载和渠道包
- [x] 1.2 在托管运行器验证兼容客户端及安装卸载，修正后续发布工作流
- [x] 1.3 公开 Scoop 源，提交 WinGet PR，同步首页
- [ ] 1.4 微软 CLA 确认、WinGet 审核与公共源安装
- [ ] 1.5 Chocolatey 社区提交和收录

## 2. 证据

- 先推送 5384ff3，再推送附注标签 v1.0.22-beta.4。首次运行 50960945156 因旧版 WinGet 的架构地址警告未发布。[恢复运行](https://github.com/iamshen/DeskKit/actions/runs/50961791006) 按原标签和完整提交校验后成功。Release 是预发布，未设置 Latest。README 两个直链均已下载，与 SHA256SUMS.txt 和 Release digest 一致。
- MSI SHA256 为 4a65ef2e1dff57508576b3e98d24128c67bead4aa373735677bb0ee318ab5bc7，ZIP 为 70e73db09b1327e27b89e324c4e6989c6c4219f450e15c5d52fb755de83d4933。
- [独立安装验证](https://github.com/iamshen/DeskKit/actions/runs/50962662986) 两项成功。Windows 运行器 WinGet 更新至 1.30.320，清单验证、使用本地清单下载安装和卸载通过。Chocolatey 从原始 nupkg 安装卸载通过，两个渠道均读回正确来源和 1.0.22-beta.4+5384ff3 版本。本地复验 actionlint、tests/smoke/package-channels.ps1 与 Scoop JSON Schema 通过。
- Windows Sandbox 断网使用 Scoop fdd8f6a、原始 bucket 清单与预缓存的发布 ZIP，安装、卸载、重装和持久化数据读回通过。两种 MSI 来源安装卸载也通过。启动器退出 0，客户端与启动器均已退出。公开 bucket 提交 iamshen/scoop-bucket@416dc31，远端清单与本地 blob 相符。
- [WinGet PR 513877](https://github.com/microsoft/winget-pkgs/pull/513877) 等待 CLA。渠道密钥尚未配置，Chocolatey 需凭据补交原始工件，公共源收录尚未验证。
