# 交付

提交信息：test(release): verify the 258c218 text and image distribution

## 发布物与载荷

源码 `258c21806f8ee276b1d8f95af81e7ed228d32f61`。SDK 11.0.100，App 和 CLI 走 `scripts/package-portable.py` 的正式 win-x64 Native AOT 入口。WiX 4.0.6 用 `scripts/package-installer.py --version 1.0.8 --portable <ZIP> --wix <wix.exe> --output <MSI>` 从该 ZIP 构建每用户安装包。包保存在仓库 `publish`，用新提交号文件名生成，保留既有产物。

| 产物 | 字节 | SHA-256 |
| --- | ---: | --- |
| `DeskKit-258c218-win-x64-portable.zip` | 6,551,984 | `33ef2734888232aeb0266372e72cdf1380faea55ef2fbe7bd7dac9ac8b1e5fb3` |
| `DeskKit-258c218-win-x64.msi` | 5,402,624 | `1debc1abbc77ae5b89201d84f9b734454051e81f25ee13e0aed7f5ba3b4f0319` |

既有提醒组合包 `integrated.msi` 与本次重新构建的 ZIP 的 App SHA-256分别为 `2bbd504227ff430f83b56ceecc3f7b22f5bdb55dc135655f6d03b1e4d1da4805` 和 `9e18bd22fd7b99a7dcdc5ff2704afaa1bbcc66ff713e6eaec89a30d995c16ceb`，已有 MSI 解包与新 ZIP 比较还发现 CLI 摘要不同。两个构建记录的程序集信息版本分别含 `cc05e56` 和 `258c218`。本次保留重新打包的配套 MSI，旧组合数据只用于识别来源，当前结果单独归档。

配套 MSI 的四个二进制与新 ZIP 逐项相同。管理解包验证了每用户范围、内嵌柜、升级表、开始菜单快捷方式及原生 CLI/SQLite。另从 ZIP 解出空便携标记与原生 CLI，在独立资料目录完成待办写入和读回。[MSI 检查](installer-check.txt) · [ZIP 检查](portable-check.txt)

| 共同文件 | SHA-256 |
| --- | --- |
| `DeskKit.exe` | `9e18bd22fd7b99a7dcdc5ff2704afaa1bbcc66ff713e6eaec89a30d995c16ceb` |
| `DeskKit.Guard.exe` | `546e4664d1256f4cb55ec4756754e11afe70413ceca880accb780cc45d84a9e2` |
| `deskkit-cli.exe` | `35ff0783b31e3574c5ee43056c2ddddc412e4646e65e7119fc98e8cc9f43cdb0` |
| `e_sqlite3.dll` | `6ad8e149f8ce3ed3716402b4b3a2268ebbdc7b64391b5fafed747e03bb1b9418` |

## 装机测量与签核

**测量完成，发布交付门槛未通过。** 六轮均超过 25,000,000 B。首次可用、原生图标恢复、文件与目录刷新、已保存图片重开均通过。

Windows Sandbox 22621.3296，单屏 96 DPI，工作区 1520×873。每轮新建独立资料和缓存，以无参数的已安装宿主启动，12 个文件、便签、待办、月历近期均有真实内容。复用真实托盘、搜索结果、设置开关和外部像素校验。夹具在保持窗口原尺寸的情况下优先放置较高窗口，并断言四窗可见、互不重叠且位于工作区内。首次可用是新进程到真实宿主可用，在粘贴图片前结束计时，系统文件缓存按自然状态保留。

| 对 / 变体 | 退出 | 四窗合计 B | ≤25,000,000 B | 首次可用 ms | <500 ms | 最慢刷新 ms | 图标恢复 ms |
| --- | --- | ---: | --- | ---: | --- | ---: | ---: |
| 1 / 文本 | 正常 | 26,025,984 | 超限 | 340.35 | 通过 | 135.81 | 90.09 |
| 1 / 图片 | 正常 | 26,550,272 | 超限 | 264.01 | 通过 | 136.00 | 91.05 |
| 2 / 图片 | 强杀 | 26,902,528 | 超限 | 231.44 | 通过 | 135.73 | 69.58 |
| 2 / 文本 | 强杀 | 26,247,168 | 超限 | 238.80 | 通过 | 135.66 | 61.14 |
| 3 / 文本 | 正常 | 25,706,496 | 超限 | 265.60 | 通过 | 136.03 | 84.67 |
| 3 / 图片 | 正常 | 27,000,832 | 超限 | 234.71 | 通过 | 135.39 | 84.23 |

实际粘贴 1920×1080 PNG，文件 19,879 B，附件逐字节与原图一致。三个图片样本在组合窗内均读回两种测试色各 1,360 像素，图内中心命中便签。最后一次正常退出后，以同资料和缓存运行同一应用。重开 247.87 ms 可用，无错误弹窗，图内命中及两组像素再次通过，退出码为 0，Explorer 图标恢复。每个正常及强杀样本都读回守护退出码 0 和原始图标偏好。安装退出 0，六轮脚本结束时标准错误为空。[原始四窗记录](measurements.jsonl) · [图片重开](image-reopen.json) · [来宾安装结果](guest-install-exit.txt) · [运行状态](status.txt)

此前 `c8a3ffa` 的三对安装文本为 26,566,656–26,943,488 B、图片为 27,275,264–27,639,808 B。本次与旧版本分别测量，期间源码和夹具摆放顺序均有变化，差额无法归因给某一变更。这次装机实测覆盖单屏 22621.3296。另有下述 22631 主机安全挂载试验。24H2+ 和混合 DPI 尚未覆盖。[旧版对照](../2026-12-04-verify-reopened-image-release/delivery.md)

## 22631 主机安全挂载补测

从上述便携 ZIP 解包复核四个二进制后，运行 `mounted-host-performance.py --rounds 2 --check-thresholds` 并显式传入相同 App 和 CLI。实际使用安全挂载入口。夹具先逐窗打开再关闭，完成搜索、设置和刷新后再打开组合四窗，主机真实 Explorer 图标偏好在开始与退出时一致。两轮均验证守护退出码 0。

| 轮 / 退出 | 首次可用 ms | 四窗合计 B | 旧夹具最慢像素观察上界 ms |
| --- | ---: | ---: | ---: |
| 1 / 正常 | 241.94 | 31,100,928 | 253.40 |
| 2 / 强杀 | 220.15 | 31,621,120 | 258.28 |

主机夹具仍使用旧像素观察法，测量交互顺序与安装六轮不同，两组单独报告。22631 这两轮最终断言失败，原始阈值结果指出两次均超出工作集及刷新指标，首次可用均小于 500 ms。相对 25,000,000 B，主机四窗超出 6,100,928 和 6,621,120 B。装机四窗最大超出 2,000,832 B。现有数据无法从这些差异识别系统、交互顺序或观察方法各自的贡献。[主机原始数据](host-22631.jsonl) · [阈值断言](host-22631-stderr.txt)

## 复验入口

在固定源提交运行 `python -X utf8 -B scripts/package-portable.py --output <ZIP>`，随后从 ZIP 打包 1.0.8 MSI。执行 `tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP>` 核对管理解包和四文件摘要。将 MSI 以 `DeskKit-x64.msi` 映射到隔离来宾的 `C:\fixture`，同时放入 Python 运行时、`tests/smoke` 的 Python 夹具和 `run-installed-desktop-sandbox.ps1`。登录运行 `run-installed-desktop-sandbox.ps1 -Rounds 3 -ImageNoteSha256 9e18bd22fd7b99a7dcdc5ff2704afaa1bbcc66ff713e6eaec89a30d995c16ceb`，把新建的输出目录映射为 `C:\results`。
