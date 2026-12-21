# 交付

提交消息 test(release): verify 1.0.14 clean install and upgrade

## 正式载荷

源码 86127af，SDK 11.0.100，WiX 4.0.6。用 python scripts/package-portable.py --output <ZIP> 生成 win-x64 Native AOT，再运行 python scripts/package-installer.py --portable <ZIP> --version 1.0.14 --output <MSI> --wix <wix.exe>。两件均按提交号保存在共享仓库 publish，回读 SHA-256 与测试副本一致。旧版 1.0.13 两件保留并核对散列。

- DeskKit-86127af-win-x64-portable.zip 共 6,580,034 B，SHA-256 为 FD777FBF9757E159950CD3DBADF4ABF3ABF8BE0D5E24CBCB2694B6D0DE9F28C7。
- DeskKit-86127af-win-x64.msi 共 5,427,200 B，SHA-256 为 C183BD492683F05EF08DDA9C617CC0D7840A86C0E7FD0202748F6345545CDD8C。

tests/smoke/user-installer.ps1 -Msi <MSI> -Portable <ZIP> 通过四载荷一致性、内嵌 cabinet、按用户安装、升级和快捷方式表、管理解包及原生 CLI SQLite 读写。python -X utf8 -B tests/smoke/portable-package.py <ZIP> 验证正常启动、托盘、便携目录、窗口挂载、待办与守护协议，退出 0。[载荷](sha256.txt) [便携烟测](portable-smoke.txt)

## 真实安装与恢复

在禁网络和剪贴板重定向的 Windows Sandbox 22621.3296、96 DPI 单屏单独运行 tests/smoke/run-installed-desktop-sandbox.ps1 -Rounds 3 -ImageNoteSha256 E5414814A71A666AD92FA97311104A1B45870FBC216ED1B57EDA608B0C688E41。六次均打开非空四窗，计宿主与守护工作集之和。四轮正常退出、两轮强杀均恢复图标偏好与实际可见性，守护退出 0。文件与目录冷暖增删和图标的 72 个像素上界最慢 135.8772 ms。已保存图片重开 290.70 ms。每轮均超过 25,000,000 B，4.19 仍开放。24H2+ 和混合 DPI 未覆盖。[六轮原始记录](measurements.jsonl) [重开](image-reopen.json) [安装日志](msi-excerpt.txt)

| 轮次 | 便签 | 工作集 B | 冷启动 ms | 恢复 ms |
|---|---|---:|---:|---:|
| 1 | 文本 | 25669632 | 348.08 | 87.40 |
| 1 | PNG | 25837568 | 250.53 | 92.01 |
| 2 | PNG | 25632768 | 257.60 | 69.99 |
| 2 | 文本 | 25235456 | 257.88 | 78.04 |
| 3 | 文本 | 25333760 | 261.68 | 77.25 |
| 3 | PNG | 25669632 | 261.35 | 79.85 |

## 独立来宾

- [升级脚本](run-upgrade.ps1) 配合 [升级探针](verify-upgrade.py) 从 1.0.13 实际使用后原位安装 1.0.14。Windows Installer 仅登记新产品，桌匣快捷方式一致。数据库、原始 PNG、布局、设置和自建文件哈希一致，待办和便签记录、窗口与恢复通过。[升级前](before-upgrade.json) [升级后](after-upgrade.json) [结果](upgrade-status.txt)
- 在另一全新来宾从正式 ZIP 复制原生载荷并启用便携标记，正常挂载。排除文件与关闭自动归类后的新增文件可打开，重启、撤销、相邻边界、移动后再重启、空白点透、原生菜单、Ctrl 拖出至 Explorer 均通过，源和目标内容均核对。主机复制结果与退出码 0 后才发送确认。[脚本](run-unfiled.ps1) [探针](unfiled.py) [日志](unfiled-result.txt)
