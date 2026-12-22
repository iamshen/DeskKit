# SignPath 免费签名申请准备

[申请入口](https://signpath.org/apply) · [基金会条件](https://signpath.org/terms) · [签名政策](code-signing.md) · [构建说明](build.md)

## 申请前

1. 将本次变更推送到公开 main 后，匿名访问下方许可、政策、源码和下载链接。核对 GitHub 识别 MIT。新发布说明会自动带政策链接，已有下载页需另行补链。只引用实际公开的版本。
2. 确认 iamshen 的提交、审阅和签名审批职责及两个平台的多因素认证。申请人姓名、联系邮箱和账号验证只在官方表单填写。单人维护情况如实披露，若需独立审批人，先落实人选。
3. 核对自有代码、图标、截图和随包组件的来源及再分发权。MIT 仅覆盖有权授权的内容，第三方组件保留各自条款。不得包含私有组件或进行商业双重许可。
4. 核对自动更新请求是否触发基金会用户数据条款。如审核要求安装时披露并提供关闭选项，先完成相应改动。不要承诺程序完全不联网。

## English application draft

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
- **产品信息**。签名前逐个核对自有 PE 的 ProductName 为 DeskKit，ProductVersion 在同一构建中一致。核查 DeskKit.exe、deskkit-cli.exe、DeskKit.Guard.exe、DeskKit.DesktopPrimaryMenu.dll 和 DeskKit.InstallerCleanup.dll，按基金会要求配置元数据限制。scripts/release.ps1 已对三个 EXE 强制检查产品名、完整产品版本和文件版本。菜单及安装清理 DLL 仍需在纳入签名前单独核验。保留公测版本与 MSI 数字版本的映射。
- **构建顺序**。现有 scripts/release.ps1 未接入签名。获批后先签自有 PE，再用签后文件组装便携 ZIP。安装清理 DLL 当前在 package-installer.py 内编译，需要在 WiX 嵌入前完成签名。不要在签名后重新编译覆盖文件。
- **菜单身份包**。通过 scripts/build-primary-menu.ps1 的 -Publisher 传入证书实际主体，不能猜测或沿用测试值。按 [SignPath 格式说明](https://docs.signpath.io/artifact-configuration/reference) 签名 MSIX，再使用同版本身份包、菜单 DLL 和图标生成 MSI，最后签 MSI。未获确认前保留普通包和经典入口。
- **发布**。在受保护的发布环境配置审批与服务凭据，拒绝来自 PR 的签名请求。核验签名链、时间戳、发布者、版本及最终 SHA256SUMS，使用最终文件生成渠道清单。在无测试证书的干净来宾验证一级菜单、升级和卸载。确认成功后再更新公开政策的状态。
