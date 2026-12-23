# DeskKit 构建与打包

Core 管理模型、规则与存储，Host 管理桌面窗口与渲染，Shell 管理系统菜单、拖放、目录监听与缩略图，Widgets 管理轻办公组件，Search 管理索引与搜索。App 装配模块，Cli 提供本地诊断。

在 Windows x64 安装 .NET 11 SDK、Visual Studio 的“使用 C++ 的桌面开发”工作负载（MSVC x64/x86 工具及 Windows SDK）。在仓库根目录运行：

~~~powershell
dotnet build
dotnet publish src/DeskKit.App -c Release -r win-x64
~~~

发布目录为 src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/。便携标记放在 DeskKit.exe 旁，约定见 portable.flag.example。规格原稿存档见 docs/specs/DeskKit-PRD-v1.md，M1 实测结果见[桌面宿主基座验收记录](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-04-m1-desktop-host-foundation/tasks.md)。

解决方案只包含产品项目。发布所需的图标、签名输入和分发渠道检查位于 `scripts/checks/`。本地构建日志和截图可放在仓库根目录的 `artifacts/`，该目录由 Git 忽略。正式打包输出在 `publish/`。

开发机在仓库根目录运行 `python scripts/package-portable.py` 可生成 `publish/DeskKit-win-x64-portable.zip`。将 ZIP 解压到可写目录后启动 DeskKit.exe，同目录的 portable.flag 会让程序使用旁边的 data 和 cache 文件夹。解压包包含命令行、恢复守护和 SQLite 原生库。

正式打包还会用 MSVC x64 和 .NET SDK 11 在临时目录训练原生 SQLite。默认从 SQLite 官网下载 3.53.4 源码，离线打包可将环境变量 `DESKKIT_SQLITE_SOURCE` 设为本地 `sqlite-amalgamation-3530400.zip` 的绝对路径。两种方式都核验 SHA-256。训练只使用合成数据。更新 SQLite 时须同步核对 [构建脚本](../scripts/sqlite/profile_sqlite.py) 中的来源、包散列、功能开关和导出接口。直接运行 `dotnet publish` 仍使用 NuGet 中的原生库。

当前用户安装包使用 WiX 4 和 MSVC x64 构建工具。运行 `python scripts/package-installer.py --version 1.0.0` 可生成 `publish/DeskKit-win-x64.msi`，其中版本号应取实际发布版本。安装目录为 `%LOCALAPPDATA%\Programs\DeskKit`，开始菜单提供「DeskKit」入口。可用 `--wix` 指定 WiX 可执行文件路径。

Windows 11 桌面空白处的一级菜单需要随 MSI 提供已签名且受目标系统信任的身份包。构建时同时传入 `--identity-msix`、`--identity-dll` 和 `--identity-assets`，分别指向与 MSI 同版本的签名 MSIX、配套 x64 菜单 DLL 和图标目录。三段版本的第四位按 0 匹配。直接构建时应用继承 `--version`，使用 `--portable` 时请提供同版本 ZIP。普通 MSI 或身份注册失败时使用经典菜单，可在「显示更多选项」中找到。菜单注册与 DeskKit 功能均无需登录。

应用图标保存在 `src/DeskKit.App/Assets`。修改矢量绘制脚本后运行 `pwsh -NoProfile -File scripts/draw-app-icon.ps1` 重建 ICO 和标识包 PNG。执行 `python scripts/checks/app-icon.py <发布目录>/DeskKit.exe` 核对成品资源。

## GitHub 公测发布

分支推送和 PR 执行 Release 构建、Chocolatey 审核等待逻辑核对与 AOT 检查。在 Actions 手动运行 DeskKit 可下载试打包产物，不会创建 Release。发版前把 README 中的公测版本及两个直链一起改为目标标签并提交。确认 main 已推送后，在对应提交上创建并推送标签，例如：

~~~powershell
git tag -a v1.0.22-beta.1 -m "DeskKit 1.0.22 公测 1"
git push origin refs/tags/v1.0.22-beta.1
~~~

仅接受 vX.Y.Z-beta.N，X、Y 为 0–255，Z 为 0–654，N 为 1–99，各段无多余前导零。标签不可复用，修订时递增 N。Actions 用自带 GITHUB_TOKEN 创建预发布版，上传 MSI、便携 ZIP 和 SHA256SUMS.txt。建议限制公测标签的创建与修改权限。公测不使用 latest 下载链接。

本地复验用 PowerShell 7.4 以上执行 `./scripts/release.ps1 -Tag v1.0.22-beta.1`，需要 Python 3、WiX 4.0.6 及上述工具链。EXE 产品版本保留公测后缀，文件和 MSI 版本用 X.Y.(100×Z+N)，例如 1.0.2201，确保连续公测可升级。将来开放正式通道前需沿用单调递增的数字映射。

## 公测包管理器

仅从包含渠道支持的新公测标签开始分发。旧版 MSI 不识别安装来源。手动运行 DeskKit 工作流可用测试版本演练生成和检查，下载 Actions 的 DeskKit-channels 工件查看清单及 nupkg。演练不向任何源发布。

自动提交前，在 iamshen/DeskKit 的 Settings → Secrets and variables → Actions 配置仓库密钥。限制公测标签创建权限，仅允许受信任的发布提交使用这些密钥。

| 渠道 | 密钥 | 一次性准备 |
| --- | --- | --- |
| WinGet | WINGET_TOKEN | 按 [WinGetCreate 说明](https://github.com/microsoft/winget-create/blob/master/doc/token.md) 配置 public_repo 权限，首次 PR 留意 CLA 和社区审核。 |
| Scoop | SCOOP_BUCKET_TOKEN | 向 [iamshen/scoop-bucket](https://github.com/iamshen/scoop-bucket) 授予仅该仓库 Contents 读写权限，允许向 main 提交。 |
| Chocolatey | CHOCOLATEY_API_KEY | 使用 Chocolatey Community 维护者账户的推包密钥，确认 deskkit 包名可用或已有维护权限。 |

DeskKit 自有代码采用 [MIT](../LICENSE) 许可。新标签须包含 LICENSE，渠道清单使用同一许可。签名前参阅 [SignPath 申请与接入准备](signpath.md)。发布流程复用已校验的公测产物。GitHub 预发布成功后三个作业独立执行，缺密钥的渠道会在摘要中标为跳过。WinGet 提交 PR，Scoop 更新 bucket/deskkit.json，Chocolatey 上传预发布包。提交成功仍需检查各源收录状态。失败时核对已有 PR 和版本后仅重跑失败作业，避免重复提交。跳过的渠道可用本次原始工件手动补交，不重建同一标签的 MSI。

Chocolatey 作业按仓库排队。社区列表可能隐藏待审包，因此按标签从新到旧逐个查询精确包版本，跳过未上传的版本。已有目标包不重复推送。最近一次提交仍为 Submitted 时每 2 分钟复查一次，转为 Approved 或 Exempted 后继续。检查步骤上限 120 分钟，每次请求失败后间隔 30 秒重试，最多尝试 3 次。超时或状态异常时停止上传，核实社区状态后仅重跑 Chocolatey 作业。WinGet 和 Scoop 独立执行。

在 Windows PowerShell 7.4+、Chocolatey CLI 和支持 1.28 清单的 WinGet 环境下，完成上节同标签构建后可本地复验。示例标签仅用于演练。

```powershell
./scripts/package-channels.ps1 -Tag v1.0.22-beta.3
./scripts/checks/package-channels.ps1 -Tag v1.0.22-beta.3
```

收录后在独立环境分别验证，升级或卸载前先退出 DeskKit。同一用户选择一种安装方式。WinGet 和 Chocolatey 共用当前用户 MSI，使用同一 Windows 账户运行。Scoop 保留 data 和 cache。以上渠道由包管理器升级，直接下载安装保留托盘更新入口。Chocolatey 的 beta.3 写作 beta03，以保证 beta09 到 beta10 的顺序。

```powershell
winget install --id iamshen.DeskKit.Beta -e
winget upgrade --id iamshen.DeskKit.Beta -e
winget uninstall --id iamshen.DeskKit.Beta -e

scoop bucket add iamshen https://github.com/iamshen/scoop-bucket
scoop install iamshen/deskkit
scoop update deskkit
scoop uninstall deskkit

choco install deskkit --pre
choco upgrade deskkit --pre
choco uninstall deskkit
```
