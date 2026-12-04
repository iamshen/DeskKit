# 交付

提交消息：`test: measure calendar default heap reclamation`

## 判断

默认堆的低碎片模式确认是 2。指定 `GetProcessHeap()` 的 `HeapOptimizeResources` 能立即降低静置驻留，方向键或重开后没有稳定净收益，且安装试验的首个方向键三对都变慢。保留诊断证据，产品不调用此 API；原生日期按钮与无障碍行为无须修改。[HeapSetInformation](https://learn.microsoft.com/en-us/windows/win32/api/heapapi/nf-heapapi-heapsetinformation) [选项结构](https://learn.microsoft.com/en-us/windows/win32/api/winnt/ns-winnt-heap_optimize_resources_information) [HeapSummary](https://learn.microsoft.com/en-us/windows/win32/api/heapapi/nf-heapapi-heapsummary)

## 隔离预览

基线 `d2141d0`，Windows 11 22631，.NET SDK 11.0.100。实际 win-x64 Native AOT 从 `dotnet publish src/DeskKit.App -c Release -r win-x64` 发布并以 `--preview-calendar` 打开隔离月历。诊断 App 为 7,318,528 B，SHA-256 `012D2ABBF9CF03E4F360EB8F9245260ECADB7174232EC6EE5CA8E70C3E71B7BF`。

- 三组 `HeapWalk` 交错中，月历近期展开时的一次优化使默认堆驻留立即减少 413,696–598,016 B，1.4 秒后仍少 344,064–520,192 B。三组默认堆同时与活动块相交的驻留量只变 0 至 +4,096 B，活跃分配变 +926 至 +1,230 B，USER/GDI 对象均无增减。采样间的少量活跃分配变化也出现在空操作。三组关闭后优化使默认堆驻留再减 655,360–774,144 B。关闭前后 USER 对象自然从 79 降到 15，回收前后均保有 15。走查按地址判断页是否含枚举到的活动块；其余页可能含堆元数据。
- 上述三次打开回收的堆提交量不变。关窗后两组提交量减少 2,265,088 / 1,728,512 B，另一组不变。驻留下降不等同于撤销提交，USER 对象计数也不能识别默认堆的单个所有者。
- 去掉 `HeapWalk` 后，组内净 `MEM_PRIVATE` 驻留变化在打开后为 −512,000 / −647,168 B，关闭后为 −999,424 / −884,736 B，证明结果并非由走查自身触发。预览两组方向键后及重开后的收益仍不稳定。完整原始记录见 [走查组](preview-walk-d2141d0.jsonl) 和 [无走查组](preview-summary-d2141d0.jsonl)。

## 实际 MSI

基线 `831486b`，Windows Sandbox 22621、单屏 96 DPI。实际用户 MSI 1.0.4、5,382,144 B 及 SHA-256 `0CA1F0AD4E2434A0F78E182542379582360EE8C302E04B6262A250C56898D67A`。MSI 正常安装返回 0，安装后的宿主哈希为 `10B25547D57F564C025B14C1A8F7EEEEC443CB6D80E771506AAD39B955763B76`。同一诊断二进制无参数启动三组九个新进程，实际挂载 Progman，映射格、便签、待办和月历均可见，另经真实搜索结果和设置开关窗。九轮均关闭并恢复 Explorer 图标和原始偏好，收集驻留时关闭堆走查。

下表为宿主与守护总工作集的组内净变化，计算候选的前后变化减去对照同阶段的前后变化。负值为减少。交互时间是实际原生控件状态变更及焦点校验前的同步方向键消息耗时，重开计到重新发现原生窗口与 42 个日期按钮。

| 组 | 可见时 1.4 秒净变化 B | 首次方向键后净变化 B | 方向键耗时差 ms | 关窗后 1.4 秒净变化 B | 重开后净变化 B | 重开耗时差 ms |
| --- | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | −712,704 | −32,768 | +2.68 | −716,800 | +176,128 | −18.21 |
| 2 | −700,416 | −151,552 | +7.14 | −851,968 | −12,288 | +4.52 |
| 3 | −561,152 | +131,072 | +1.18 | −798,720 | +24,576 | +2.71 |

可见时单次 API 实测 0.0711–0.0910 ms，关窗后 0.1000–0.1065 ms。API 成本不包含随后的页回补。首个方向键三组保留同一批原生按钮并取得相邻日期真实键盘焦点。末组两个候选与对照均通过 MSAA 名称读回。可见候选绝对总工作集 26,882,048–26,959,872 B，离 25,000,000 B 仍有差距，采样点为优化后 1.4 秒。

完整样本、装机哈希及验收结果分别见 [安装组](installed-summary-831486b.jsonl)、[安装后二进制](installed-hashes.txt) 和 [来宾结果](installed-status.txt)。

## 复跑

在隔离树通过 `git apply calendar-heap-probe.patch` 加载归档中的探针；旧预览二进制缺少此补丁的常规装机调用端，预览调用一致。将 [采样脚本](calendar-default-heap.py) 拷到 `tests/smoke`，使用同目录的月历无障碍和装机宿主夹具。预览运行 `python -X utf8 -B tests/smoke/calendar-default-heap.py --app <App> --cli <CLI> --output <JSONL>`，无走查组增加 `--summary-only --groups 2`。

安装包从同一隔离树运行 `python -X utf8 -B scripts/package-installer.py --version 1.0.4 --wix <wix.exe> --output <DeskKit-x64.msi>`。隔离来宾需要 `C:\package`（MSI）、`C:\python`（x64 Python 及标准库）、`C:\fixture`（[安装与启动脚本](run-installed-calendar-default-heap.ps1) 及 `tests` 下的探针和依赖）只读映射，以及 `C:\results` 可写映射。登录后运行安装脚本。禁止将诊断 MSI 用作产品发布包。
