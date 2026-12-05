# 交付

提交消息 `test(release): verify DeskKit 1.0.13 install and in-place upgrade`。

## 发行文件

源码 `1fc086d`，SDK 11.0.100，WiX 4.0.6。通过标准 portable 打包脚本产生 Win64 Native AOT ZIP，再用该 ZIP 构建 1.0.13 每用户 MSI。共享仓库的两个交付副本与测试载荷逐字节核对。原 1.0.12 的 `DeskKit-ded1a31-win-x64.msi` 和 `DeskKit-ded1a31-win-x64-portable.zip` 继续保存在 `publish`。

| 仓库路径 | 大小 B | SHA-256 |
| --- | ---: | --- |
| `publish/DeskKit-1fc086d-win-x64-portable.zip` | 6,556,975 | `3dd0f1cabd7e265b7c07bbfd39f75d2096b8d7aba92e4806dbce9a669e625bd2` |
| `publish/DeskKit-1fc086d-win-x64.msi` | 5,406,720 | `c89a2f6641d577ca34bd34a5f8d23bfe3ceb97e8b10d8a1a42821783c49d2078` |

实际 MSI ProductVersion 为 1.0.13。独立的 `user-installer.ps1` 退出 0，核对 ZIP/MSI 四个载荷 SHA-256、内嵌 cabinet、每用户、升级和快捷方式表、管理解包、原生 CLI 和 SQLite 往返。公开 ZIP 使用空布局正常启动验证了托盘、正常数据和缓存目录、原生待办，以及守护正常、崩溃、损坏文件和错误宿主处理。[完整摘要](sha256.txt) [ZIP 正常入口](portable-smoke.txt)

## 安装升级

单独 Windows Sandbox 中，实际安装 1.0.12 并经旧版窗口打开真实的 1920×1080 PNG 便签。用户资料还含一张普通待办、一张已完成旧清单待办、一项月历日程、实际布局、设置及附加文件。直接执行 1.0.13 安装。Windows Installer API 在前后分别只找到一个相关产品，旧 ProductCode `{E4D0C9E4-8464-47BE-BD9C-4031099638AE}` 替换为 `{367CA958-3C3E-4843-8196-E9EC51CD93CF}`。升级日志记录对此旧产品执行 RemoveExistingProducts，主安装和旧产品移除成功。

安装前后 SQLite、PNG、布局 JSON、设置 JSON、附加文件五个 SHA-256 均一致。新 CLI 能读取旧清单的完成记录，真实宿主能打开非空格子、原便签、待办和月历，便签原图哈希仍相同，窗口的两种 PNG 测试色各读回 1,360 像素、图像中央命中便签。升级后正常退出，守护退出 0 并恢复 Explorer 图标和偏好。初次夹具从 HKCU 卸载列表取产品显示名未查到记录，旧 MSI 状态为 0。改用 Windows Installer 的同升级码产品枚举和版本 API 后重新在干净来宾通过。[首个探针错误](upgrade-first-probe.txt) [升级日志摘录](upgrade-msi-excerpt.txt) [旧版资料与窗口](before-upgrade.json) [升级后读回](after-upgrade.json) [升级状态](upgrade-status.txt)

## 发行前主线复验

`1fc086d` 的 App、CLI Native AOT 发布与 57 项测试通过。系统 Recent 工作进程关闭与超时、本地回退、真实系统快捷方式合并通过。本机安全挂载三周期六次搜索和原便签定位重开，四条既有管道的句柄原值不变，守护退出 0。独立写入边界夹具复验了取消与读取器早退前后的管道所有权。[正常宿主句柄记录](recent-combined-host.jsonl)

## 干净安装与发布判定

**六轮安装态四窗均超过 25,000,000 B，发布交付门槛未通过。** 六轮冷启动、像素刷新和桌面恢复均通过。Windows Sandbox 22621.3296、单屏 96 DPI、1520×873 工作区。实际每用户干净安装，无参数启动。每轮拥有独立资料和缓存，非空格子映射十二个真实文件，便签、待办和月历无重叠，实际打开并关闭搜索及设置。先读宿主和守护原始工作集，再读回便签像素。

| 对／变体 | 退出 | 四窗工作集 B | 首次可用 ms | 最慢更新 ms | 图标恢复 ms |
| --- | --- | ---: | ---: | ---: | ---: |
| 1／文本 | 正常 | 26,226,688 | 375.63 | 135.1650 | 90.81 |
| 1／图片 | 正常 | 26,107,904 | 246.18 | 135.6507 | 80.79 |
| 2／图片 | 强杀 | 26,030,080 | 235.78 | 134.6455 | 58.37 |
| 2／文本 | 强杀 | 25,563,136 | 263.48 | 134.9162 | 65.18 |
| 3／文本 | 正常 | 26,075,136 | 238.95 | 135.1444 | 83.63 |
| 3／图片 | 正常 | 26,456,064 | 221.92 | 135.7478 | 90.02 |

三轮 1920×1080 PNG 均经 Sandbox 的原生剪贴板实际粘贴，20.45–20.62 ms 后可见，磁盘原始 PNG 与输入逐字节一致，图像中央命中便签。最后一轮正常退出后保留相同资料和缓存，重新启动 284.25 ms 可用，读回原图像素和命中，守护随之清理。六轮 Explorer 原生图标与偏好均恢复，守护的退出码均为 0。24H2+ 和跨屏 DPI 尚待实机验证。[六轮原始记录](measurements.jsonl) [原图重开](image-reopen.json) [MSI 安装退出](clean-msi-excerpt.txt) [测试状态](clean-status.txt)

## 复现

在固定源码运行 `scripts/package-portable.py --output <ZIP>`，再用 `scripts/package-installer.py --version 1.0.13 --portable <ZIP> --wix <wix.exe>`。用 `tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP>` 和 `python -X utf8 -B tests/smoke/portable-package.py <ZIP>` 复验包。

在两个独立 Sandbox 映射所有测试输入到只读 `C:\fixture`、空输出到 `C:\results`。清洁安装使用现有 `run-installed-desktop-sandbox.ps1 -Rounds 3 -ImageNoteSha256 <新版App哈希>`。升级来宾准备 `DeskKit-previous-x64.msi`、`DeskKit-x64.msi`、`before-app-sha256.txt`、`after-app-sha256.txt` 和相同 Python 与 smoke 依赖。将案内 Python 装入夹具的 `tests`，登录执行案内脚本。两来宾均关闭网络和剪贴板重定向。[升级来宾入口](run-upgrade.ps1) [升级场景](verify-upgrade.py)
