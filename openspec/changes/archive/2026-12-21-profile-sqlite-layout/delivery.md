# SQLite 训练布局
## 基线和方法

基线 aa44bb4，应用、CLI 和原生守护来自 516a073 的 1.0.16 ZIP。隔离目录只用官方 SQLite 3.53.4 源包，SHA-256 1e71ddf93849c6a6ecf58b827c0692073d2dd7ee40196158068f7b29f422e87d。沿用 [原生等价性案](../2026-12-05-evaluate-native-sqlite-size/delivery.md) 的 sqlite.def、package-stubs.c 和资源生成脚本。将 ZIP 解到 nuget，源码解压到同级，复制上述 def、c 和 package-original.res 到根，创建空 o2 子目录作为编译输出。两种训练在不同的空目录运行。

使用 Visual Studio 18 x64，保持 /O1 和全部功能宏，增加 /GL、/LTCG。先 /GENPROFILE，再 /USEPROFILE。初次 Python ctypes 找不到 pgort140.dll，训练时才在插桩副本旁放置同工具链运行库。最终测量只复制重新链接的 e_sqlite3.dll 到 pgo，确认不依赖训练运行库。

## 独立 SQL 训练

执行 [build.cmd](build.cmd) <根目录> <仓库>。训练两次进程分别建库、重开，合并两个计数文件。另跑 check-interop.py，用全新临时库测原版、旧 /O1 和 PGO 版先写而原版再读，以及原版写、三种 DLL 各自再读。起初重复使用已更新的库使未送达断言失败，重新建库隔离该写入后全部 12 步通过。验收覆盖 WAL、FTS5 trigram、FTS4、RTree、提交、回滚与备份。原版和候选的 sourceid、编译功能选项、371 个导出序号与名称、版本及 manifest 均一致。最终 DLL 1,482,752 B，SHA-256 55F964DADDF75B2B4AF7792A315F1737724C45BEB56DA609DC6A222D18DDE26F。[接口](abi.txt) · [资源](resources.txt) · [训练摘要](profile.txt) · [独立进程页](interop.jsonl)

重开时原版 1,384,448 B，旧 /O1 为 1,056,768 B，PGO 581,632 B。用 [mounted.py](mounted.py) --smoke tests/smoke --root <根目录> --out <JSONL> nuget pgo pgo nuget 测 Win11 22631 安全挂载，真实四窗 SQLite 分别 1,277,952 / 1,048,576 / 1,048,576 / 1,277,952 B。宿主与守护总计 30,691,328 / 31,416,320 / 29,401,088 / 31,502,336 B。两对的合计走势相反。主机测试经历五个窗口分别开关、文件刷新再开四窗，与正式新装序列分开看。[主机四轮](sql-mounted.jsonl)

## 应用训练

另用 [train.cmd](train.cmd) <根目录> <仓库> <本案目录> 在相同工具链的独立工作目录生成插桩 DLL，调用[真实四窗](train.py)，正常退出后使用一次计数文件链接。候选 SHA-256 A872DB2340D7DCB71BFB62F44B43366A156DC662165C1E92DA7B664A4E3C6668，导出、CFG、功能宏、资源与双向兼容均复核。独立 SQL 重开驻留 1,105,920 B。仅对应用训练的 DLL 再跑真实新进程 pgo nuget nuget pgo。[训练过程](training.json) · [编译器计数](app-profile.txt) · [接口](app-abi.txt) · [双向兼容](app-interop.jsonl)

|轮次|DLL|首次静置 SQLite B|四窗 SQLite B|宿主与守护四窗 B|
|---|---|---:|---:|---:|
|1|应用训练|499712|524288|30658560|
|2|原版|999424|1277952|30994432|
|3|原版|999424|1277952|30584832|
|4|应用训练|499712|524288|30474240|

四窗映像两对均减少 753,664 B。进程合计各减少 335,872 和 110,592 B。八轮均完成实际文件刷新、守护退出及主机桌面偏好核验，包含两次强杀。[应用训练后四轮](app-mounted.jsonl)

当前仅归档实验。应用训练需要本机窗口交互，且工作集收益随训练负载明显变化，不能直接并入常规发布流程。后续应以不涉及真实桌面的等价存储操作训练并复测正式 MSI。无新增 NuGet 包，未改变已发布的 SQLite。

提交 test(perf): compare SQLite profiles from SQL and mounted workloads
