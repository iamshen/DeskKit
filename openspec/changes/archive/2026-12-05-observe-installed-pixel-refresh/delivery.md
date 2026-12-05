# 交付

提交信息：test(fences): trace installed pixel observation phases

## 历史事件和同包复测

旧 Windows Sandbox 22621.3296 中，已安装的 WIC 对照 App 无参数启动。第 2 对 async 的冷 TXT 删除上界为 257.6073 ms，冷 TXT 添加与完整图标为 134.2359 ms。原样保留该失败行。旧采样只有末次匹配上界，无法复原文件操作耗时或已有失配发生的位置。[历史原始行](historical-slow-row.jsonl)

复测仍使用该 MSI，SHA-256 `b230980f90435595ed9ccae6af452cd6f40991d451320ef3939d1b5d95a54807`，来宾安装 App SHA-256 `ac80ebf67b29df6c9c05f4e552c94f4c515dee98effe608ac454d633e5a7d0bb`。实际 MSI 退出 0。沿用原诊断流程在正常无参数 App 中执行 direct→async、async→direct。正常退出和强杀均保留原四窗和 Explorer 恢复，四次守护退出码为 0。产品、包及旧来宾结果保持原始字节，测试没有启用安全挂载的提交信号。[复测原始 QPC](installed.jsonl) · [安装退出](guest-install-exit.txt) · [夹具状态](status.txt)

## 观察证据

显式开启观测时，外部 Python 记录原起点、文件操作的开始和结束、每一次原生 PrintWindow 和位图拷贝的开始和结束，以及原比较函数的观察时刻和匹配情况。原有文件名比较、校准 Shell 图标比较、删除基线比较和 200 ms 上界仍按原路径运行。对 16 组冷暖操作的 113 次读回，逐次核对 QPC 顺序和匹配，从首个匹配时刻准确重算所有上界，并验证原布尔判定。实测最慢像素上界 136.1426 ms，所有文件操作最多 0.4230 ms，单次 PrintWindow 最长 104.6245 ms。[逐操作归纳](observed-phases.jsonl)

| 对 / 模式 | 冷 TXT 删除文件操作 ms | 最后一次失配观察 ms | 匹配 PrintWindow 开始–结束 ms | 清空像素观察上界 ms |
| --- | ---: | ---: | ---: | ---: |
| 1 / direct | 0.2808 | 101.9675 | 101.9711–133.6151 | 133.6874 |
| 1 / async | 0.2194 | 102.0165 | 102.0207–133.8960 | 134.0014 |
| 2 / async | 0.2474 | 102.7807 | 102.7846–133.9903 | 134.0527 |
| 2 / direct | 0.2247 | 104.5712 | 104.5790–135.6917 | 135.7821 |

同条件第 2 对 async 的第一次 PrintWindow 从起点后 0.2610 到 102.7101 ms，返回旧画面。第二次调用返回匹配的清空区域，结束后位图拷贝耗时 0.0321 ms，最终上界为 134.0527 ms。这证明该轮的文件 I/O 和像素拷贝只占很小一部分，主要时间处于 PrintWindow 调用区间。实际合成提交可能发生在读回之间或调用过程中。此次未重见 257.6073 ms，历史超限维持原判定，现有资料不足以把历史延迟归于文件监听、提交或一次特定的读回。

## 复跑

从已保存的同一旧 WIC 诊断 MSI 映射标准安装夹具到隔离 Windows Sandbox。以本案版本的 `tests/smoke` 为探针，在临时夹具加入 [旧工作流快照](legacy-wic-workflow.py) 以及 [仅该旧流程使用的首次图片观察补丁](legacy-initial-picture.patch)。来宾正常安装后，以 `observe-installed-refresh.py legacy-wic-workflow.py --out <JSONL> --sha256 <App SHA-256>` 执行原两对。使用 `summarize-readbacks.py <JSONL>` 重算 200 ms 判定与读回阶段。未开启时常规工作流不收集 QPC 记录。
