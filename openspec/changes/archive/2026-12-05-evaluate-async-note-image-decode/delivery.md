# 交付

提交信息 perf(notes): decode attachment previews off the UI thread

## 生命周期

正常便签在后台读取 WIC 并传输像素。一次解码打开一个同发布包 Native AOT 子进程，使用原 WIC STA，按现有尺寸上限返回 BGRA。线程之间通过窗口消息传递完成编号。应用时复核文件元数据、尺寸和 DPI，且只接受当前请求。并发便签共享一个解码名额，文件格使用独立的图标队列。

延迟 360 ms 的原生窗口中，EDIT 收到 WM_CHAR 后在 2.8752 ms 内写入“z”，彼时解码进程仍在运行。追加、来回切图并改变视口只提交最新图，177×100 的两种颜色各 2,900 像素。关闭窗口时在途进程退出，迟到结果未应用。强杀宿主时另一在途进程在 4.3567 ms 内退出。原图与 SQLite 引用保留，未操作宿主剪贴板。 [输入、尺寸与关闭](diagnostic-preview.jsonl)

修复前，同路径替换在完成时显示“图片不可用”。修订版收到过期结果后自行读到替换图，两色各 1,360 像素。删除只有首次解码，换成坏文件重试一次后稳定失败。两例在静置观察期未再请求解码。附件身份在本次请求完成时校验。 [替换复现](replacement-before.jsonl) [修复验证](replacement-after.jsonl)

原型的 2 秒限时换成了仅由宿主持有写端的输入管道，取消、正常退出或宿主强杀均能关闭写端。4096×4096 24bpp BMP 输出 160×160 BGRA，无人为延时约 40 ms，注入 2,300 ms 延时约 2,340 ms，回包 SHA-256 均为 93840fe975a95bf319d31da1b7e424f70947e78a7989113144a6f9c1c8eaf4a5。

## 原生预览与诊断安装

以 522710c 的同源诊断 EXE 比较直接和异步 WIC。PNG、BMP、JPEG、GIF、TIFF 的八组回包与先前直接 WIC 基准逐字节相同，保留透明 PNG alpha 0、136、255 和缩放中间值。最大回包为 2048×2048、16,777,216 B。宿主实窗为 22631.3296、96 DPI，更高 DPI 用等效目标大小验证。 [回包和正反序预览](diagnostic-preview.jsonl)

| 操作 | 直接消息返回 ms | 异步消息返回 ms | 直接实际像素 ms | 异步实际像素 ms |
| --- | ---: | ---: | ---: | ---: |
| 第一次粘贴 | 18.96–19.84 | 8.86–9.62 | 53.99–54.54 | 58.09–59.09 |
| 放大 | 5.59–5.82 | 2.02–2.14 | 35.22–36.22 | 52.14–53.20 |
| 换至上一张 | 4.95–5.02 | 1.62–1.71 | 33.07–33.09 | 51.41–52.25 |

消息返回到达更早。放大与切图的实际像素读回上界增加约 16–19 ms，其中包含父窗读回和颜色核对。

Windows Sandbox 22621.3296 中，用同一诊断 MSI 1.0.13 交错测已保存的同一张 PNG。独立探针在宿主响应后验证首次图片像素，再测有文件格、便签、待办、月历和守护的工作集，期间打开并关闭搜索和设置。四窗阶段及刷新前，解码子进程均已退出。

| 对 | 路径 | 宿主可用 ms | 已保存图片像素 ms | 首次静置 B | 四窗 B | 读图后再静置 B | 最慢刷新 ms |
| --- | --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 直接 | 352.40 | 396.40 | 21,295,104 | 27,099,136 | 27,066,368 | 136.2938 |
| 1 | 异步 | 249.87 | 289.89 | 20,516,864 | 26,292,224 | 26,296,320 | 136.6070 |
| 2 | 异步 | 247.90 | 279.61 | 20,516,864 | 26,206,208 | 26,218,496 | 135.3036 |
| 2 | 直接 | 257.58 | 285.96 | 21,524,480 | 26,550,272 | 26,832,896 | 134.7446 |

完整四窗减少 806,912／344,064 B，读图后再静置减少 770,048／614,400 B。宿主 WindowsCodecs 从 524,288 B 到 0，完整工作集保留守护与共享页。四臂文件、目录冷暖新增及删除、Shell 图标匹配、正常和强杀后的原始图标偏好均验证，守护返回 0。整个组合仍高于 25 MB。

初版第二对异步冷 TXT 删除像素读回曾达 257.6073 ms，文件格图标 worker 的冷状态已验证，静置采样时未观测到活跃 WIC 子进程。这一探针没有分开该次帧提交与读回。修订包的反序全部通过。 [初版原始样本](diagnostic-initial-installed.jsonl) [修订版原始样本](diagnostic-installed.jsonl) [修订版来宾状态](diagnostic-installed-status.txt)

修订诊断 App SHA-256 fe7a2459440ca113e25a8edc365cd1e39976107a367593ee6808b58cc94c8660，ZIP 6,558,291 B 和 b19d4db17dd853c27cf18032c29aee5cd20d10daff4e769efcaa6db499649f4c，MSI 5,406,720 B 和 4df85426be9599d45371476d5e06fcfa037133e844cec3f7d6f8c04b9ea7a9cb。补丁在独立 522710c 工作树通过 git apply --check。 [诊断补丁](diagnostic-v2.patch)


## 默认启用的正式包

基于当时最新 main 7623fd1 的实现提交 67a3190，按仓库发布入口构建 Native AOT App 和 CLI，实际 WiX 每用户 MSI 1.0.13 安装，无调试环境变量、延时和内部计时。发布 App SHA-256 c17c095c3cc05e832d9fd2b4a572e418ee0f1a68565c25ef6d2a77988858b8ef。ZIP 为 6,556,938 B，SHA-256 e28a02906ca25d51245d1a1b188cba3862656f8bed302317acd92d8d0db4cb0b；MSI 为 5,402,624 B，SHA-256 b15e41106d40a053aa43a13223c6b60848d1885b034c4782ce30907ae995a27e。两个装机样本使用临时来宾文件和来宾隔离桌面，宿主目录、图标及剪贴板未变更。分支随后重放到只添测量和证据的 1cbb9e2，安装产物对应原构建提交。

| 退出 | 宿主可用 ms | 已保存图片像素 ms | 首次静置 B | 四窗 B | 读图后再静置 B | 最慢刷新 ms | 恢复观察 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 正常 | 369.70 | 415.58 | 20,873,216 | 26,537,984 | 26,505,216 | 135.9177 | 78.65 |
| 强杀 | 257.32 | 327.54 | 21,016,576 | 26,042,368 | 26,189,824 | 135.1728 | 74.87 |

两轮守护归零，Explorer 偏好和列表还原，实际 PNG 像素和命中通过，原图字节与十二个起始桌面文件未改变，宿主 WindowsCodecs 都为 0。完整四窗仍超 25,000,000 B。Windows 11 24H2+、真实多屏和显示器实机 DPI 切换未覆盖。 [正式装机原始样本](product-installed.jsonl) [来宾状态](product-installed-status.txt)

本机 22631.3296 直接使用同一正式 ZIP 的原生 EXE。便签预览中的 DirectWrite 像素、MSAA、滚动、字号、附件和重启，另存原图的取消及逐字节一致，以及图片卷帘及重绘烟测均通过。dotnet test DeskKit.slnx -c Release --nologo 通过 57 项。 [原生便签冒烟](product-native-note.txt) [卷帘和驻留](product-note-residency.jsonl) [测试输出](product-tests.txt)

另用真实 9,000×6,000 透明 PNG 请求 2048×2048 视口，返回 2048×1365、11,182,080 字节。直接 WIC 和诊断子进程端到端分别为 161.076 与 163.452 ms。附加 2,300 ms 人为延时仍可在 2,466.358 ms 交回相同 BGRA，原图未变更。 [大尺寸验证](large-image.txt)

## 复跑

在干净的 522710c 工作树应用 diagnostic-v2.patch 并用 dotnet publish src/DeskKit.App -c Release -r win-x64 -o <诊断输出> 生成诊断 App。将 tests/smoke 加到 PYTHONPATH，调用 python -X utf8 -B note-async-decode-probe.py --app <原生 App> --out <新 JSONL> --protocol <同步对照案 protocol.json>；同路径替换使用 --replacement。large-protocol.py 需先前同步诊断 App 与当前异步诊断 App 两者。 [预览及生命周期脚本](note-async-decode-probe.py) [大图脚本](large-protocol.py)

用 scripts/package-portable.py 和 scripts/package-installer.py 打包，应用 installed-observation.patch 到测试脚本副本。在禁用网络和剪贴板的 Sandbox 提供只读 C:\fixture，内放 DeskKit-x64.msi、app-sha.txt、Python、tests/smoke 的脚本副本、installed-note-async-decode.py 与 run.ps1，另映射可写 C:\results。诊断默认交错四轮，正式包在 fixture 增加 product-run.flag 后以正常入口跑两轮。 [安装观察补丁](installed-observation.patch) [安装计量脚本](installed-note-async-decode.py) [来宾入口](run.ps1)
