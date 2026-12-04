# 交付

提交信息：test(perf): 测量安装态图片便签四窗驻留

## 口径与已有证据

PRD 便签场景包括截图粘贴、原图保存、按显示尺寸缩略显示。此前独立便签的 1920 × 1080 PNG 对照记录了首次预览的私有驻留与 WindowsCodecs 映像页，且已验证同视口解码复用。当前复用该尺寸与正式安装四窗探针，衡量宿主与守护的原始工作集合计。既有两类结果各有自己的启动、窗口和采样口径。[PRD](../../../../docs/specs/DeskKit-PRD-v1.md) · [独立便签记录](../2026-12-04-reuse-note-viewport-picture/tasks.md)

两组均正常启动相同 MSI 安装的宿主。首次可用在主程序启动至托盘可应答、原生图标接管和文本便签出现时记录。图片组随后通过来宾 Windows 剪贴板 `PNG` 格式向正常便签编辑控件发送 `WM_PASTE`，并比较落盘原图字节。测量阶段保留这张便签，使其与文件格、待办和月历均不重叠。两组均打开并关闭搜索和设置，静置 5 秒后采样。像素核对在工作集读数之后执行，从原生合成窗口提取合成 PNG 的双色边缘围合矩形。正常退出与强杀分配于相同的各对顺序。

## 正式产物

基线 `1471a7a` 使用 SDK 11.0.100、WiX 4.0.6。从主仓 `publish` 留存下列版本化产物。ZIP CRC 通过，来宾安装后按 ZIP 中相同主程序 SHA-256 验证，正式目录不存在 `portable.flag`。

| 文件 | 字节 | SHA-256 |
| --- | ---: | --- |
| DeskKit-1471a7a-win-x64.msi | 5,386,240 | `575F2F8CF312350252BE62B6DAABDF7138AFB964266AFD50888A019CC69015EA` |
| DeskKit-1471a7a-win-x64-portable.zip | 6,531,945 | `A34562E90A1A09C47AF1F38868EB7BB0CE5E7915A4CC9FF69EE52D8EA68CAB02` |
| ZIP 的 DeskKit.exe | 7,354,368 | `0358CC2D5FDB26BE16BA10EA3D4C340CF19F3158A9859A0C119CF3975CA038FC` |

打包命令为 `python -X utf8 -B scripts/package-portable.py --output <版本 ZIP>` 和 `python -X utf8 -B scripts/package-installer.py --version 1.0.0 --portable <版本 ZIP> --wix <wix.exe> --output <版本 MSI>`。

## 首轮恢复启动观察

首轮在恢复便签尚未 Show 时读取编辑控件，未产生有效采样。修正等待后两次新来宾的文本轮次完整通过，而图片轮次已通过正常粘贴和原图字节核验，随后在第二次启动出现格子但在 5 秒、12 秒内均未观测到托盘。第二次尝试延长观察并给两组同样的 1 秒退出交接。该记录保留启动失败现场及相邻的文本轮次，主对照在单次已可用的安装宿主内导入图片，另行检查真实重开。[12 秒异常](restore-startup-attempt-stderr.txt) · [同来宾文本轮次](restore-startup-attempt-text.jsonl)

## 三对安装态结果

同一 Windows Sandbox 22621.3296、96 DPI，安装一次后使用六份重新初始化的用户数据和缓存。顺序为文本/图片、图片/文本、文本/图片。主测量的启动时间在导入之前读取，图片组另录粘贴至已解码图片控件更新标题的上界。

| 对 | 退出模式 | 文本四窗 B | 图片四窗 B | 图片减文本 B | 文本/图片可用 ms | 文本/图片恢复 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: |
| 1 | 正常 | 27,279,360 | 27,242,496 | −36,864 | 444.79 / 247.07 | 97.36 / 100.42 |
| 2 | 强杀 | 26,849,280 | 27,283,456 | +434,176 | 355.17 / 237.91 | 58.57 / 107.01 |
| 3 | 正常 | 26,968,064 | 27,615,232 | +647,168 | 230.27 / 250.64 | 84.56 / 90.98 |

**两组各三轮均超过 25,000,000 B 的四窗门槛。** 图片组的四窗合计高出门槛 2,242,496–2,615,232 B。图片组和文本组的成对四窗差方向不全一致。首静置的图片组分别增加 532,480、978,944、901,120 B，此时只显示文件格和便签。守护退出码均为 0，桌面恢复为原生列表可见、原偏好未隐藏，恢复凭据按流程消失。[六轮原始 JSONL](measurements.jsonl)

原图为 1920 × 1080、19,879 B 的确定性 PNG，SHA-256 为 `74257e2dbacd8c4e424d7466ddf90f6f181a34baa29af8838a04933767a6ed48`。三次原图落盘且退出后逐字节一致。三次首静置的实际图片框为屏幕坐标 `[180,232,300,300]`，移入四窗布局后均为 `[108,160,228,228]`，尺寸均为 **120 × 68 屏幕像素**。两个固定颜色每轮各命中 1,360 像素，矩形中心的 Windows 原生命中属于便签。粘贴至图片控件标题更新为 10.23–15.45 ms。

刷新共 24 个冷/热文件及目录场景，工作进程状态和实际 Shell 像素全部达到 200 ms 门槛。文本组最大像素观察上界 135.91 ms，图片组最大 195.72 ms，来自第 2 对的冷目录图标。同组新增名称上界为 164.58 ms。

### 图片已保存后真实重开

在完成六轮后，用同一已安装程序重开保留图片的资料。格子在 36.28 ms 出现，托盘在 138.53 ms 曾出现，随后宿主显示原生 `DeskKit 无法启动`。消息为 `Could not find file '…/icon-recovery-<SID>.bin.tmp'.`，没有观测到便签。单独诊断结束后原生桌面图标与偏好均恢复。先前的“无托盘”可由已创建托盘随后释放解释，本案的启动读数不代表带原图的恢复启动。[原生错误及读回](image-reopen.json)

## 复跑

来宾只读映射 `C:\fixture`，内含真实 MSI（`DeskKit-x64.msi`）、Windows x64 Python 及标准库（`python\python.exe`）、仓库的 `run-installed-desktop-sandbox.ps1`，以及 `tests` 子目录中的 `calendar_window.py`、`fence-refresh.py`、`mounted-host-performance.py`、`installed-desktop-performance.py`、`installed-image-note-performance.py`。将输出目录映射为可写 `C:\results`，关闭主客机剪贴板共享和联网。用下列启动命令走真实静默安装与 3 对采样。

```powershell
powershell -WindowStyle Hidden -NoProfile -ExecutionPolicy Bypass -File C:\fixture\run-installed-desktop-sandbox.ps1 -ImageNoteSha256 0358cc2d5fdb26be16ba10ea3d4c340cf19f3158a9859a0c119cf3975ca038fc
```
