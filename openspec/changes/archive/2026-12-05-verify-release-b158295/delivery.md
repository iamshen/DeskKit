# 交付

提交信息：test(release): verify the DeskKit 1.0.10 distribution

## 发行与载荷

用提交 `b1582957c1b9b2dc2d5f0e27dcbd5e61b8882773`、SDK 11.0.100 和 WiX 4.0.6 生成正式 win-x64 Native AOT。由 `scripts/package-portable.py` 发布 App 与 CLI；用 `scripts/package-installer.py --version 1.0.10 --portable <ZIP> --wix <wix.exe> --output <MSI>` 从这份 ZIP 打包。两个新文件写入仓库 `publish`，既有发行文件保留。发行源码快照早于后续剪贴板修复 `5283297`。

| 产物 | 字节 | SHA-256 |
| --- | ---: | --- |
| `DeskKit-b158295-win-x64-portable.zip` | 6,553,107 | `6728dc53c6afffb527b2780f230ab7ea2d5c4f65a3711cfda19e35663b0ea9ce` |
| `DeskKit-b158295-win-x64.msi` | 5,402,624 | `7c7016afd9665a41b9ad16867bbce341ba04cca6254509bee6226328f8984cf5` |

配套的四个原生载荷逐项一致，App 摘要为 `0c712cb405728b4b66c3e1b104d63ec1466ba0ca4cad20fd774310d1c6d53b02`。MSI 元数据值为 1.0.10。实际管理提取核对每用户范围、内嵌柜、升级表和开始菜单目标。另用原 ZIP 解出的 CLI 在临时资料目录完成 SQLite 待办写入与读取，并验证空便携标记和 ZIP CRC。[完整摘要](sha256.txt) · [MSI 版本](msi-version.txt) · [MSI 检查](installer-check.txt) · [ZIP 检查](portable-check.txt)


## 实际装机与签核

**测量完成，发布交付门槛未通过。** 六轮四窗原始工作集均高于 25,000,000 B。首次可用、刷新、PNG 原图保存、图标恢复和图片重开均通过。

Windows Sandbox 22621.3296，单屏 96 DPI，可用工作区 1520×873。使用正常 MSI 安装和无参数宿主。每轮从独立资料和缓存启动，保留 12 文件映射格、已恢复便签、非空待办和月历近期，以及实际搜索结果和设置开关。组合采样时四窗可见、原尺寸且无遮挡，搜索与设置已关闭。首次可用从新进程开始，样本在粘贴图片前已记录，系统文件缓存保持自然状态。

| 对 / 变体 | 退出 | 四窗合计 B | ≤25,000,000 B | 首次可用 ms | <500 ms | 最慢刷新 ms | 图标恢复 ms |
| --- | --- | ---: | --- | ---: | --- | ---: | ---: |
| 1 / 文本 | 正常 | 26,398,720 | 超限 | 361.36 | 通过 | 135.3657 | 94.93 |
| 1 / 图片 | 正常 | 26,906,624 | 超限 | 248.61 | 通过 | 135.0530 | 84.15 |
| 2 / 图片 | 强杀 | 27,074,560 | 超限 | 251.90 | 通过 | 134.3166 | 65.07 |
| 2 / 文本 | 强杀 | 25,645,056 | 超限 | 236.82 | 通过 | 135.7166 | 69.87 |
| 3 / 文本 | 正常 | 25,759,744 | 超限 | 240.91 | 通过 | 135.5218 | 83.65 |
| 3 / 图片 | 正常 | 26,406,912 | 超限 | 242.55 | 通过 | 135.3229 | 82.97 |

图片组三轮通过原生便签剪贴板粘贴，并逐字节确认原始持久化附件等于 1920×1080 PNG，PNG 为 19,879 B，SHA-256 `74257e2dbacd8c4e424d7466ddf90f6f181a34baa29af8838a04933767a6ed48`。三轮都验证图片中央屏幕命中便签，两种测试色分别有 1,360 像素。最后一次正常退出后用旧资料和缓存重开，280.52 ms 可用，两种测试色各 1,360 像素且中央命中，退出 0，无错误对话框。各轮正常及强杀均由真实守护收尾，读回 Explorer 图标及原有偏好，守护退出码 0。来宾安装及原夹具退出 0，标准错误为空。[六轮原始数据](measurements.jsonl) · [图片重开](image-reopen.json) · [安装退出](guest-install-exit.txt) · [运行状态](status.txt)

此前 1.0.8 真实安装测量也超过四窗内存门槛。两次在独立来宾测量，应用各有独立发行摘要，之间含多项源码变化，差额不能归因给某个改动。本轮尚未覆盖 24H2+、双屏或混合 DPI。[1.0.8 装机记录](../2026-12-05-verify-release-258c218/delivery.md)

## 复跑

在同一固定提交执行 `python -X utf8 -B scripts/package-portable.py --output <ZIP>`，再从该 ZIP 打包 1.0.10 MSI。用 `tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP>` 复核载荷。MSI 在 Sandbox 中映射为 `C:\fixture\DeskKit-x64.msi`，同目录准备 Python 运行时、登录脚本及 `tests\` 下的现有冒烟探针。登录执行 `run-installed-desktop-sandbox.ps1 -Rounds 3 -ImageNoteSha256 0c712cb405728b4b66c3e1b104d63ec1466ba0ca4cad20fd774310d1c6d53b02`，把新结果目录映射为 `C:\results`。
