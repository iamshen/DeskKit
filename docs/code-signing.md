# Code signing policy

DeskKit 已提交免费签名申请，尚待审核。当前公测包未使用 SignPath 签名。下载后可对照同一 [GitHub Release](https://github.com/iamshen/DeskKit/releases) 的 SHA256SUMS.txt 核对文件完整性。校验和不能证明发布者身份。

**Status — application submitted, pending review.** No SignPath approval or signature is claimed. The following attribution will apply only to releases signed under the proposed arrangement.

> Free code signing provided by [SignPath.io](https://about.signpath.io/), certificate by [SignPath Foundation](https://signpath.org/)

## Roles and review

The proposed author, committer, reviewer and signing approver is [iamshen](https://github.com/iamshen), the repository owner. Before signing, all team members must use MFA on GitHub and SignPath. A maintainer must review changes from outside contributors, including build scripts and workflow changes.

Only DeskKit artifacts traceable to a reviewed source revision and its GitHub Actions build are eligible. The approver must verify the tag, commit, build and requested files and manually approve each signing request. Third-party binaries must not be signed as DeskKit. A failed or unapproved signing request must never be presented as a signed release.

## Privacy policy / 隐私说明

桌面布局、便签、待办、日历和搜索索引保存在本机。直接下载安装的公测版启动约一分钟后自动访问 GitHub 检查更新，此后约每 24 小时检查一次，也可从托盘手动检查。确认升级后才下载更新包。由包管理器接管升级时不启用内置更新。更新请求不包含桌面文件、便签或搜索内容。

DeskKit stores its layout, notes, tasks, calendar and search index locally. When available, Everything can process file searches via local IPC. It is a separate, optional application and is not bundled. See [Everything FAQ](https://www.voidtools.com/faq/).

Direct-download beta builds query the public GitHub Releases API automatically about one minute after startup, then every 24 hours, or on manual request. Version comparison happens locally. Downloads require confirmation. GitHub and its download infrastructure can receive the IP address, request time, requested URL and user agent (DeskKit-BetaUpdater). The updater does not upload desktop files, notes or search queries. See the [GitHub Privacy Statement](https://docs.github.com/en/site-policy/privacy-policies/github-general-privacy-statement). Package-managed installations leave updates to their package manager.

## Removal / 卸载

退出 DeskKit 后，安装版可从 Windows「设置 → 应用 → 已安装的应用」卸载。便携版请先备份 data 目录，再删除解压目录。包管理器安装的版本请通过原渠道卸载。
