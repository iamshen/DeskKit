# 安装态图文回归
## 正式载荷

提交 test(release): validate 1.0.16 in a serialized Windows Sandbox

基于 516a073，使用 SDK 11.0.100 运行 python -X utf8 -B scripts/package-portable.py --output <ZIP>，再以 scripts/package-installer.py --portable <ZIP> --version 1.0.16 --output <MSI> --wix <WiX 4> 构建用户包。两次生成原生代码，ZIP 6,580,191 B，MSI 5,423,104 B。pwsh -NoProfile -File tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP> 行政解包、四项载荷、用户 MSI 注册、快捷方式、升级表、CLI 和 SQLite 通过。[全部散列](sha256.txt) · [解包结果](check.txt)

## 单来宾部署

从禁网、禁剪贴板映射的空白 Windows Sandbox 启动。输入只读映射到 C:\fixture，含 tests/smoke 下 Python 脚本与[升级探针](verify-upgrade.py)置于 tests 子目录，Python 3.13 置于 python 子目录。MSI 分别为 DeskKit-x64.msi 和 DeskKit-previous-x64.msi（e2d938c 的 1.0.15）。before-app-sha256.txt 和 after-app-sha256.txt 是对应版本的宿主 SHA-256。独立空输出映射至 C:\results，来宾执行 [run.ps1](run.ps1)。主控以 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration <配置.wsb> -TimeoutSeconds 400 运行，读回最终状态并备份后写入 confirmed.txt。该脚本在同一来宾内先测六轮文本和图片，随后卸载、安装旧版再原位升级。

运行期间启动器 8728、客户端 12448。另一个 PowerShell 进程用 -CheckOnly 实测被全局锁拒绝，退出 1 且提示 holds the lock。再次枚举仍为同两个 PID。
来宾 Windows 11 22621.3296，单屏 96 DPI。新装、卸载、旧版安装及原位升级均成功，来宾最后的 [状态](status.txt) 经主控读回并复制证据。统一入口退出码 0。来宾关机后及主机三轮完成后，Get-Process WindowsSandbox* 两次计数均为 0。

|便签|宿主和守护 B|可用 ms|最慢像素 ms|退出|恢复 ms|
|---|---:|---:|---:|---|---:|
|文本|25403392|349.32|135.7163|正常|97.73|
|图片|25174016|246.57|135.9080|正常|93.39|
|图片|24838144|240.69|135.9333|强杀|60.64|
|文本|25174016|256.01|135.7908|强杀|75.11|
|文本|25014272|277.17|135.5876|正常|92.39|
|图片|24797184|256.76|135.4703|正常|79.18|

实测时非空文件格、便签、待办、月历可见，搜索与设置已关闭。72 项文件名、图标及删除像素观测均通过，冷暖工作进程状态符合预期，守护全部退出 0，Explorer 恢复原状。6 轮中 4 轮仍超过 25,000,000 B，最大差额 403,392 B，父案 4.19 保持开放。已保存图片重开 284.83 ms，两个色区各 1360 像素。[完整读数](measurements.jsonl) · [图片重开](image-reopen.json)

1.0.15 到 1.0.16 的数据库、PNG、布局、设置和用户附加文件逐项比对一致，旧版已完成待办与附件保留，快捷方式同名。升级后无参数打开可用 274.23 ms，四窗 24,846,336 B，正常退出恢复 96.98 ms。[升级前](before-upgrade.json) · [升级后](after-upgrade.json)

## M2

在 Windows 11 22631 主机从新 ZIP 解压，用 python -X utf8 -B tests/smoke/minimal-fence-residency.py --scope host --app <DeskKit.exe> --cli <deskkit-cli.exe> --rounds 3 --default-only --measure-refresh --output <JSONL> 退出 0。真实宿主和守护，临时资料、12 个文件。三轮合计 21,172,224 / 21,168,128 / 21,172,224 B，均低于 23 MB 且仍高于 20 MB 优化目标。可用 207.94 / 198.10 / 187.16 ms，最慢像素 178.6975 / 191.6977 / 190.6676 ms。守护退出均为零。[原始记录](host.jsonl)

24H2+、混合 DPI 双屏、手动锁屏和热插拔无新增覆盖。
