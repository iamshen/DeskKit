# 交付

提交信息：test(release): verify the DeskKit 1.0.12 distribution

## 产物和载荷验证

源码 `ded1a31c1ed0859120bc825b6cdc2461e69b8c8a`，.NET SDK 11.0.100 和 WiX 4.0.6。通过正式 `scripts/package-portable.py` 发布 win-x64 Native AOT App 与 CLI，再由 `scripts/package-installer.py --version 1.0.12 --portable <ZIP> --wix <wix.exe>` 装包。两个新文件均保存在仓库 `publish`，此前发布物保留。

| 产物 | 字节 | SHA-256 |
| --- | ---: | --- |
| `DeskKit-ded1a31-win-x64-portable.zip` | 6,546,551 | `706eafb18b9ca5a4d750818ece9c5d03db6973bb95d93869d596978805219e7a` |
| `DeskKit-ded1a31-win-x64.msi` | 5,394,432 | `c804865f0661e37b5df7ceda3a4a7b3e273a24525bc505357c2492758c9c4a0c` |

实际 MSI 数据库产品版本为 1.0.12。两包的 App、守护、CLI 和 SQLite DLL 摘要逐一相同，App SHA-256 为 `08b124090586a2a5c9ec563795d78f5cecadc108257c6c88ee2f4320e679838d`。管理解包通过每用户范围、升级表、内嵌柜、快捷方式及原生 CLI 检查。ZIP 另通过 CRC、空便携标记和原生 CLI 在临时资料目录的 SQLite 写入及读回。[SHA-256](sha256.txt) · [MSI 版本](msi-version.txt) · [安装包检查](installer-check.txt) · [便携包检查](portable-check.txt)


## 实际装机与签核

**测量完成，发布交付门槛未通过。** 六轮四窗内存超限 6 轮，冷启动超限 0 轮，刷新超限 0 轮。

Windows Sandbox 22621.3296，单屏 96 DPI，1520×873 工作区。按同一个 MSI 正常安装，无参数启动，为每轮新建资料和缓存。实际映射格保留十二个文件，便签、待办和月历都非空，实际打开并关闭搜索和设置。按原尺寸验证四窗可见、互不遮挡，先读宿主与守护的原始工作集再读取组合窗图片像素。首次可用计时在粘贴前结束，系统文件缓存保持自然状态。

| 对 / 变体 | 退出 | 四窗合计 B | ≤25,000,000 B | 首次可用 ms | <500 ms | 最慢刷新 ms | ≤200 ms | 图标恢复 ms |
| --- | --- | ---: | --- | ---: | --- | ---: | --- | ---: |
| 1 / 文本 | 正常 | 26,214,400 | 超限 | 362.06 | 通过 | 135.4818 | 通过 | 83.66 |
| 1 / 图片 | 正常 | 26,947,584 | 超限 | 235.71 | 通过 | 136.0695 | 通过 | 93.07 |
| 2 / 图片 | 强杀 | 26,988,544 | 超限 | 335.74 | 通过 | 134.9940 | 通过 | 58.42 |
| 2 / 文本 | 强杀 | 26,075,136 | 超限 | 241.10 | 通过 | 135.5315 | 通过 | 63.59 |
| 3 / 文本 | 正常 | 26,079,232 | 超限 | 260.66 | 通过 | 136.2627 | 通过 | 90.08 |
| 3 / 图片 | 正常 | 26,730,496 | 超限 | 224.11 | 通过 | 136.3544 | 通过 | 84.89 |

三轮图片均经实际便签的原生粘贴，持久化后的 1920×1080 附件逐字节等于原 PNG。附件大小为 19,879 B，原图 SHA-256 为 `74257e2dbacd8c4e424d7466ddf90f6f181a34baa29af8838a04933767a6ed48`。三轮均核对两种测试色各 1,360 个像素，图片中央命中对应便签。最后一次正常退出后，以同一套资料和缓存重开，274.39 ms 可用，无错误对话框，图片像素和命中再次核对。六轮正常和强杀均由原生守护回收并恢复 Explorer 图标和偏好，守护退出码均为 0。[六轮记录](measurements.jsonl) · [图片重开](image-reopen.json) · [安装退出](guest-install-exit.txt) · [夹具状态](status.txt)

[同一载荷的 22631 单格测量](../2026-12-05-verify-1012-minimal-fence/delivery.md)已逐文件核对相同 App、CLI、守护和 SQLite SHA-256。该测试以安全挂载验证 M2，本案以实际接管验证 M5，工作集合计各按自己的口径判断。本轮装机实测覆盖 22621.3296 单屏，24H2+ 与跨屏 DPI 尚未实测。

## 复跑

在 `ded1a31` 使用 `scripts/package-portable.py --output <ZIP>`，再打包 1.0.12 MSI。运行 `tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP>`，在隔离 Sandbox 中把该包映射为 `C:\fixture\DeskKit-x64.msi`。配置标准 Python 运行时、测试探针与结果目录，登录运行 `run-installed-desktop-sandbox.ps1 -Rounds 3 -ImageNoteSha256 08b124090586a2a5c9ec563795d78f5cecadc108257c6c88ee2f4320e679838d`。
