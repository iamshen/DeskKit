# 交付

提交消息 `test(perf): recover the fence composition trial evidence`。

## 恢复来源

本案基于 `cc05e56` 重建。独立探针文件来自旧实验的临时目录 `DeskKit-dcomp-feasibility-7a6a9ba`，已核对源基线 `7a6a9ba` 仍可解析。宿主和来宾投放目录中的 probe.exe 和 probe.py 分别同哈希。原始数据按字节归档。原始二进制 SHA-256 `C8B299557E55A991C8A349207E50C3549A399132E9FA0ABD2BB20C51055D1DFC`，原始驱动脚本 SHA-256 `3530BC77329D645CCC2C0297C79A60FA2DABA413D1B7AD4ACDA8124308108A8F`。来宾状态为 PASS，stderr 为空。归档驱动脚本在旧脚本上新增可选的窗口位置参数。[来宾探针日志](22621-stdout.txt)

## 原始对照

以下为独立探针进程的成对字节数范围。首次差值按同一对样本的 DComp 减 ULW 计算。采样只涉及自有测试窗和进程。

| 环境 | 对数 | ULW 首次静置 | DComp 首次静置 | DComp 首次静置增加 | 隐藏后 DComp 增加 |
| --- | ---: | ---: | ---: | ---: | ---: |
| Windows 22631，D3D11 硬件 | 3 | 11,509,760–11,534,336 | 26,427,392–34,611,200 | 14,909,440–23,101,440 | 15,949,824–24,162,304 |
| Windows Sandbox 22621.3296，D3D11 WARP | 2 | 9,334,784–9,347,072 | 19,210,240–19,271,680 | 9,875,456–9,924,608 | 10,567,680–10,596,352 |

双方都通过记录中的窗口命中、原生按钮和 OLE 注册检查。两个 WARP 对中，比较的首帧和更新帧 RGB 通道差值均为零。DirectComposition 取消区域剪裁时，五个样本的透明角均无法穿透测试子窗。恢复区域剪裁后可穿透。释放 DirectComposition 设备后，22621 的两轮都无法保持改动像素，工作集仍比各自 ULW 首次读数多 1,323,008 和 1,351,680 B。22631 的三轮在释放后仍多 2,867,200–2,932,736 B，记录没有屏幕读回。继续采用 ULW。

试验只覆盖自有父子窗、单格 96 DPI 和 CPU 绘图后上传的实现。数据里没有实际 Explorer 挂载、真实文件拖放、生产渲染器、多格设备共享、DWM 或显存占用、Win11 24H2+ 与跨屏 DPI。OLE 只验证注册属性，按钮只验证 HWND、标题文字和命中。

[22631 原始结果](22631-hardware.jsonl) [22621 原始结果](22621-warp.jsonl) [来宾版本](22621-version.json)

## 恢复复核

宿主与来宾的原始数据 SHA-256 分别为 `6B6A5255B765E3DF0600130177D5106F7C7E6D2DD39FE4A83EA3EF7724AADD86` 和 `B197BA754C1E1806BA0CC757D4248E3437D74BCD9CCAE6D19D566BD4FCF39BAD`。恢复时用 Python 解析全部五对 JSONL，对比模式、交错顺序、驱动、命中及像素字段和各阶段增量。

本次用 [构建命令](build-probe.cmd) 在新临时目录重编恢复源码，退出 0。重新生成的探针 SHA-256 为 `5DAA8FEB277EB40123F42936C31CB845EBEFB2BA2DC662C88A9DCBDF94251FD1`。Windows 22631.3296 上，旧二进制与新编二进制都在默认位置的 ULW 透明角断言退出 1。诊断发现该点 `(1835,1113)` 命中另一个 HWND。将自有测试窗移至 `(500,150)` 后，复编二进制用归档探针重新配对，退出 0。DComp 首次静置比 ULW 多 13,312,000 B，更新和隐藏后各多 14,352,384 B，释放后仍比 ULW 首次静置多 2,953,216 B。两种路径均通过命中和 OLE 注册检查。此次复跑未进行屏幕 RGB 读回。恢复过程未重跑原来宾试验。[本机复编复验](22631-hardware-recheck.jsonl)

## 复跑

把 probe.cpp、probe.manifest 和 build-probe.cmd 复制到同一临时目录，以 MSVC x64 运行 build-probe.cmd。设置 `PYTHONPATH` 指向仓库 tests/smoke，再运行 `python -X utf8 -B <probe.py> --exe <probe.exe> --driver hardware --pairs 3 --skip-screen --output <新 JSONL>`。若默认位置有其他窗口遮挡，可传 `--position X Y`，选用能看到本次测试窗的同一位置。WARP 的完整 RGB 读回用独立来宾运行 [来宾入口](run-warp-sandbox.ps1)。脚本从 `C:\fixture` 读取 probe.exe、probe.py、Python x64 运行时与两个 smoke 模块，在 `C:\results` 写入原始数据。
