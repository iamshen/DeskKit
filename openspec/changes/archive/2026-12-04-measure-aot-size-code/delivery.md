# 交付

提交消息：perf: evaluate size-optimized native code without dehydration

## 构建对照

两份产物固定 `2fa3373`，.NET SDK 11.0.100 和 Native AOT 编译器 11.0.0。正常发布采用已训练的方法顺序。候选只对 App 设置 `OptimizationPreference=Size` 和 `IlcDehydrate=false`。逐行有序对比 ILC 响应文件，候选唯一新增 `--Os`，两份皆无 `--dehydrate`，同一 `--order` 和 `--method-layout:explicit`。此 SDK 在 Windows 的 Size 分支默认可能加 `--dehydrate`，因此显式禁用以隔离代码生成。[.NET 对体积与运行时取舍的说明](https://learn.microsoft.com/en-us/dotnet/core/deploying/native-aot/optimizing)

| 产物 | 基线 B | 候选 B | 差值 B |
| --- | ---: | ---: | ---: |
| DeskKit.exe | 7,389,184 | 7,258,624 | −130,560 |
| 便携 ZIP | 6,547,215 | 6,514,573 | −32,642 |
| 用户 MSI | 5,398,528 | 5,378,048 | −20,480 |
| PE `.text` 文件大小 | 3,893,760 | 3,761,664 | −132,096 |

ZIP 内 Guard、CLI、SQLite DLL 及便携标识哈希一致。安装探针每轮另核对 MSI 与实际安装后宿主的 SHA-256。原始响应文件留在本机产物根。[完整有效载荷哈希](installed-payloads-2fa3373.json) [响应文件哈希及 PE 节](compiler-and-sections.json)

## 实际 MSI

同一 Windows Sandbox 22621、96 DPI，以实际用户 MSI 1.0.2 交错安装、启动及卸载。次序为基线/候选、候选/基线、基线/候选。每次从无参数安装入口重新启动、重建隔离数据及缓存，并用同一重定向 Explorer 桌面上的十二个文件。四窗包含映射格、非空便签、待办和月历，实际走完搜索和设置后等待 5 秒，再读取宿主与守护的工作集。三对依次正常退出、强杀、正常退出。

| 组 | 版本 | 可用 ms | 首次静置 B | 四窗合计 B | 宿主 App 映像 B | 可见刷新最慢 ms | 恢复 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 基线 | 381.87 | 21,397,504 | 27,246,592 | 3,964,928 | 135.54 | 82.40 |
| 1 | 候选 | 269.49 | 20,951,040 | 26,882,048 | 4,022,272 | 135.69 | 96.17 |
| 2 | 基线 | 281.87 | 20,844,544 | 26,906,624 | 3,964,928 | 135.11 | 74.61 |
| 2 | 候选 | 272.56 | 21,069,824 | 27,078,656 | 4,022,272 | 135.76 | 58.17 |
| 3 | 基线 | 281.82 | 21,078,016 | 26,988,544 | 3,964,928 | 135.36 | 92.42 |
| 3 | 候选 | 273.98 | 21,082,112 | 27,111,424 | 4,018,176 | 136.26 | 98.07 |

六次成功挂载 `Progman`，装卸返回 0，守护均以 0 退出。强杀组宿主返回 1，预期原图标可见状态和偏好全部恢复。每轮四项文件或目录冷热增删均匹配校准像素并通过 200 ms，表中记录文件名、图标或删除观察上界的最大值。六次可用观测低于 500 ms，首对基线先启动，后两对候选观测分别快 9.31 和 7.84 ms。[六次原始数据](installed-pairs-2fa3373.jsonl) [来宾结果](installed-status.txt)

## 决策

四窗合计的候选减基线依次为 −364,544 / +172,032 / +122,880 B。第一对守护自身少驻留 229,376 B，宿主单独变化为 −135,168 B。App 映像在三对分别多驻留 57,344 / 57,344 / 53,248 B，宿主私有驻留变化 −188,416 / +110,592 / +49,152 B。保留默认生产配置，撤回候选项目参数。三组候选均超过 25,000,000 B，磁盘体积下降没有转化为稳定的四窗静置收益。

## 复跑

在 `2fa3373` 的独立工作树，分别运行 `python -X utf8 -B scripts/package-portable.py --output <variant.zip>` 和 `python -X utf8 -B scripts/package-installer.py --version 1.0.2 --portable <variant.zip> --wix <wix.exe> --output <variant.msi>`。候选应用 [项目配置补丁](candidate.patch)。将两个 MSI、有效载荷摘要 `payloads.json`、同版本 `tests/smoke` 的 Python 脚本、Python x64 运行时及 `run-paired-installed-desktop-sandbox.ps1` 按标准夹具目录映射到来宾，在新的可写输出目录运行三对。实测产物与夹具均来自 `2fa3373`。
