# DeskKit 构建与打包

Core 管理模型、规则与存储，Host 管理桌面窗口与渲染，Shell 管理系统菜单、拖放、目录监听与缩略图，Widgets 管理轻办公组件，Search 管理索引与搜索。App 装配模块，Cli 提供本地诊断。

在 Windows x64 安装 .NET 11 SDK、Visual Studio 的“使用 C++ 的桌面开发”工作负载（MSVC x64/x86 工具及 Windows SDK）。在仓库根目录运行：

~~~powershell
dotnet build
dotnet test
dotnet publish src/DeskKit.App -c Release -r win-x64
~~~

发布目录为 src/DeskKit.App/bin/Release/net11.0-windows/win-x64/publish/。便携标记放在 DeskKit.exe 旁，约定见 portable.flag.example。规格原稿存档见 docs/specs/DeskKit-PRD-v1.md，M1 实测结果见[桌面宿主基座验收记录](../openspec/changes/archive/2026-12-04-m1-desktop-host-foundation/tasks.md)。

开发机在仓库根目录运行 `python scripts/package-portable.py` 可生成 `publish/DeskKit-win-x64-portable.zip`。将 ZIP 解压到可写目录后启动 DeskKit.exe，同目录的 portable.flag 会让程序使用旁边的 data 和 cache 文件夹。解压包包含命令行、恢复守护和 SQLite 原生库。

正式打包还会用 MSVC x64 和 .NET SDK 11 在临时目录训练原生 SQLite。默认从 SQLite 官网下载 3.53.4 源码，离线打包可将环境变量 `DESKKIT_SQLITE_SOURCE` 设为本地 `sqlite-amalgamation-3530400.zip` 的绝对路径。两种方式都核验 SHA-256。训练只使用合成数据。更新 SQLite 时须同步核对 [构建脚本](../scripts/sqlite/profile_sqlite.py) 中的来源、包散列、功能开关和导出接口。直接运行 `dotnet publish` 仍使用 NuGet 中的原生库。

当前用户安装包使用 WiX 4 和 MSVC x64 构建工具。运行 `python scripts/package-installer.py --version 1.0.0` 可生成 `publish/DeskKit-win-x64.msi`，其中版本号应取实际发布版本。安装目录为 `%LOCALAPPDATA%\Programs\DeskKit`，开始菜单提供「DeskKit」入口。可用 `--wix` 指定 WiX 可执行文件路径。

Windows 11 桌面空白处的一级菜单需要随 MSI 提供已签名且受目标系统信任的身份包。构建时同时传入 `--identity-msix`、`--identity-dll` 和 `--identity-assets`，分别指向与 MSI 同版本的签名 MSIX、配套 x64 菜单 DLL 和图标目录。三段版本的第四位按 0 匹配。直接构建时应用继承 `--version`，使用 `--portable` 时请提供同版本 ZIP。普通 MSI 或身份注册失败时使用经典菜单，可在「显示更多选项」中找到。菜单注册与 DeskKit 功能均无需登录。

应用图标保存在 `src/DeskKit.App/Assets`。修改矢量绘制脚本后运行 `pwsh -NoProfile -File scripts/draw-app-icon.ps1` 重建 ICO 和标识包 PNG。执行 `python tests/smoke/app-icon.py <发布目录>/DeskKit.exe` 核对成品资源。

## GitHub 公测发布

分支推送和 PR 执行构建、测试与 AOT 检查。在 Actions 手动运行 DeskKit 可下载试打包产物，不会创建 Release。发版前把 README 中的公测版本及两个直链一起改为目标标签并提交。确认 main 已推送后，在对应提交上创建并推送标签，例如：

~~~powershell
git tag -a v1.0.22-beta.1 -m "DeskKit 1.0.22 公测 1"
git push origin refs/tags/v1.0.22-beta.1
~~~

仅接受 vX.Y.Z-beta.N，X、Y 为 0–255，Z 为 0–654，N 为 1–99，各段无多余前导零。标签不可复用，修订时递增 N。Actions 用自带 GITHUB_TOKEN 创建预发布版，上传 MSI、便携 ZIP 和 SHA256SUMS.txt。建议限制公测标签的创建与修改权限。公测不使用 latest 下载链接。

本地复验用 PowerShell 7.4 以上执行 `./scripts/release.ps1 -Tag v1.0.22-beta.1`，需要 Python 3、WiX 4.0.6 及上述工具链。EXE 产品版本保留公测后缀，文件和 MSI 版本用 X.Y.(100×Z+N)，例如 1.0.2201，确保连续公测可升级。将来开放正式通道前需沿用单调递增的数字映射。
