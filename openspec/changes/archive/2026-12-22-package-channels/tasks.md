## 1. 渠道接入
- [x] 1.1 生成并校验三种分发包，区分更新来源
- [x] 1.2 集成 Actions、文档和离线验证
- [ ] 1.3 授权后验证公开提交及三渠道真实安装升级

## 2. 证据

- Windows x64，dotnet build -c Release 退出 0，0 警告 0 错误。dotnet test -c Release --no-build 退出 0，Engine 1、Core 71 通过。scripts/release.ps1 -Tag v1.0.22-beta.3 本地演练 Native AOT、两个 EXE 图标、MSI、ZIP、SHA256 均成功，未创建标签。
- scripts/package-channels.ps1 与 tests/smoke/package-channels.ps1 对真实 beta.2 工件和本地 beta.3 生成并检查三渠道。最终 1.28 清单用 beta.3 通过 winget validate，Chocolatey 2.5.1 pack 成功，Scoop 官方 schema.json 经 Test-Json 返回 True。非法标签、错版 MSI、损坏 MSI 均按预期拒绝。
- actionlint 1.7.9 退出 0。Scoop 作业片段向本地裸仓库写入一次，重复无变更，降级拒绝。
- scripts/run-sandbox.ps1 断网来宾用首轮本地 beta.3，beta.2 升级至 winget 来源、chocolatey 与 direct 新装和三次卸载均退出 0，逐一核对 Manager 与文件版本。Scoop post_install 创建便携标记。来宾 PASS，启动器 0，客户端与启动器残留 0。合入待办基线后重跑构建及包检查。
- 公开上架、真实包管理器跨版本升级与数据持久化留待外部授权和凭据就绪，未运行远端 Actions。
