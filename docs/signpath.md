# SignPath 免费签名接入

[申请入口](https://signpath.org/apply) · [基金会条件](https://signpath.org/terms) · [签名政策](code-signing.md) · [构建说明](build.md)

## 审核期间

1. 已提交申请，GitHub 已识别 MIT。新发布说明会自动带政策链接，已有下载页需另行补链。只引用实际公开的版本。
2. 确认 iamshen 的提交、审阅和签名审批职责及两个平台的多因素认证。申请人姓名、联系邮箱和账号验证只在官方表单填写。单人维护情况如实披露，若需独立审批人，先落实人选。
3. 核对自有代码、图标、截图和随包组件的来源及再分发权。MIT 仅覆盖有权授权的内容，第三方组件保留各自条款。不得包含私有组件或进行商业双重许可。
4. 核对自动更新请求是否触发基金会用户数据条款。如审核要求安装时披露并提供关闭选项，先完成相应改动。不要承诺程序完全不联网。

## English project background

**Project** — DeskKit, maintained by [iamshen](https://github.com/iamshen)

- Repository and homepage — https://github.com/iamshen/DeskKit
- License — [MIT](https://github.com/iamshen/DeskKit/blob/main/LICENSE)
- Code signing policy and privacy — https://github.com/iamshen/DeskKit/blob/main/docs/code-signing.md
- Public downloads — https://github.com/iamshen/DeskKit/releases
- Build workflow — https://github.com/iamshen/DeskKit/actions/workflows/build-test.yml
- Build instructions — https://github.com/iamshen/DeskKit/blob/main/docs/build.md

DeskKit is a Windows x64 desktop organizer built with .NET Native AOT and native Windows APIs. It groups desktop files, provides local search, and includes sticky notes, tasks and a calendar. Core features work offline without an account. Direct-download beta builds check GitHub for updates automatically. Downloads require user confirmation.

We are applying for free OSS signing through SignPath Foundation. We distribute public beta builds as an MSI and a portable ZIP through GitHub Releases. We request signing for our own Windows executables and installer built from tagged source in GitHub Actions. We will retain manual approval for each signing request and exclude upstream binaries from individual signing.

We also plan to ship our own Windows 11 desktop context menu DLL and an external-location MSIX identity package inside the MSI. This optional integration has been tested in Windows Sandbox using a locally trusted test certificate. It has not been released as a public MSIX. Can this nested signing workflow be approved under the OSS program, and what publisher subject and artifact configuration should we use?

## 接入前检查

- **依赖**。当前 NuGet 元数据中 Microsoft.Data.Sqlite 及 Core 11.0.0 使用 MIT，SQLitePCLRaw 3.0.5 使用 Apache-2.0，SQLite 3.53.4 为公有领域。另核对 .NET 运行时、构建生成代码及相应许可和通知随包分发要求。正式打包从校验过的 SQLite 源码构建 e_sqlite3.dll，不使用基金会证书单独签它。Everything 仅通过本机 IPC 对接。
- **产品信息**。签名前逐个核对自有 PE 的 ProductName 为 DeskKit，ProductVersion 在同一构建中一致。核查 DeskKit.exe、deskkit-cli.exe、DeskKit.Guard.exe、DeskKit.DesktopPrimaryMenu.dll 和 DeskKit.InstallerCleanup.dll，按基金会要求配置元数据限制。scripts/release.ps1 已对三个 EXE 强制检查产品名、完整产品版本和文件版本。签名准备模式另检查菜单及清理 DLL。保留公测版本与 MSI 数字版本的映射。
- **构建顺序**。普通公测继续生成未签名包。签名准备与发布相互独立，禁止将演练包作为发行包。
- **菜单身份包**。通过 scripts/build-primary-menu.ps1 的 -Publisher 传入证书实际主体，不能猜测或沿用测试值。按 [SignPath 格式说明](https://docs.signpath.io/artifact-configuration/reference) 签名 MSIX，再使用同版本身份包、菜单 DLL 和图标生成 MSI，最后签 MSI。未获确认前保留普通包和经典入口。
- **发布**。在受保护的发布环境配置审批与服务凭据，拒绝来自 PR 的签名请求。核验签名链、时间戳、发布者、版本及最终 SHA256SUMS，使用最终文件生成渠道清单。在无测试证书的干净来宾验证一级菜单、升级和卸载。确认成功后再更新公开政策的状态。

## 不使用凭据的演练

在 Windows x64、PowerShell 7、Windows SDK 和 WiX 4 环境，从仓库根目录运行。每次使用新的目录。以下版本、主体仅用于验证，不能用于发行。

~~~powershell
$kits = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
$sdk = Get-ChildItem "$kits/bin/*/x64/makeappx.exe" |
    Where-Object { Test-Path "$($_.DirectoryName)/signtool.exe" } |
    Sort-Object { [version]$_.Directory.Parent.Name } -Descending |
    Select-Object -First 1 -ExpandProperty DirectoryName
$stage = 'publish/rehearsal'
./scripts/release.ps1 -Tag v0.0.0-beta.1 -SigningDirectory $stage -SdkBin $sdk -Publisher 'CN=DeskKit Test'
./scripts/checks/signing-inputs.ps1 -Stage $stage -SdkBin $sdk -Publisher 'CN=DeskKit Test'
~~~

出现一次 SignTool 的 No signature found 是预期负例。以最后的 PASS 和退出码 0 为准。也可在合入远端 main 后手动运行 [SignPath input rehearsal](../.github/workflows/signpath-rehearsal.yml)。它只读仓库，只上传 request 目录，保留三天。它不创建签名请求，不需要凭据，也不触发发布。

## 获批后的接入顺序

1. 在基金会控制台确认 GitHub Actions 构建来源、仓库、受保护标签、审批人及两次请求是否获准。记录组织 ID、项目和签名策略标识、两份工件配置标识、证书 Subject 和指纹。将服务凭据仅交给受保护的发布环境，不写入仓库。签名流程启用前，先让基金会核对 [组件配置](../scripts/signpath/components.xml) 与 [MSI 配置](../scripts/signpath/installer.xml)。二者参照 [SignPath 示例](https://docs.signpath.io/artifact-configuration/examples) 编写，未在其服务端验证。
2. 对受审发布提交使用实际标签、实际 Publisher 和全新暂存目录运行准备命令。保留同一次构建的 unsigned.zip、menu 和 request。只将 request 下六个文件作为一个 GitHub Actions 工件上传，保持文件位于归档根目录。用 DeskKit.exe 的 VersionInfo.ProductVersion（含提交后缀）及 VersionInfo.FileVersion 分别传入 productVersion、fileVersion。审批前核对构建来源、提交及文件列表。
3. 将第一轮签名结果下载到独立空目录。仅使用该次签名请求的返回值。以下变量分别取自该次构建、签名响应目录、SDK 和独立确认的证书指纹。指纹不能取自待验文件。

~~~powershell
./scripts/assemble-signing.ps1 -Stage $stage -Signed $signed -SdkBin $sdk -SignerThumbprint $thumbprint
~~~

脚本要求六个文件通过 SignTool 受信链、时间戳和证书指纹检查，核对版本与 MSIX 主体。/sha1 用于匹配证书指纹。新便携 ZIP 复用原来的 SQLite 及便携标记。组装输出位于 assembled 子目录，其中 MSI **仍未签名**。失败后不得回退到普通包冒充签名成功。

4. 第二轮只上传 assembled/DeskKit-win-x64.msi，人工批准后对返回的 MSI 再执行 signtool verify /pa /tw /sha1，指定受信证书指纹及文件路径，任何非零退出码均停止。用 WiX 解开 MSI，核对内嵌文件与第一轮签名结果。最终 MSI 和签后 ZIP 确定后再生成 SHA256SUMS.txt 和渠道清单。完成干净系统安装、一级菜单、更新及卸载验收前不要启用自动发布。
