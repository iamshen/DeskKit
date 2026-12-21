# 本地全流程原生代码排序

基线为本地 main 1bf5421 加入三个未归档提案的联合候选。对照 ZIP 为 9a719ac8，保留原部署顺序，按 96 DPI 运行断网新装、编辑、日历、同步、搜索、整理和撤销。首次操作后便携版主程序映像实际驻留 5,275,648 B。

## 复训步骤

1. 复制源码、Directory.Build.props 和 global.json 到隔离目录，排除 bin 和 obj。用 SDK 11.0.100 执行 `dotnet publish src/DeskKit.App -c Release -r win-x64 -p:Version=1.0.22`。临时工程通过 IlcArg 的 `--map:<绝对路径>` 输出 base.xml，保留部署顺序。
2. 训练版另加 `-p:_InstrumentReachability=true` 与临时 IlcArg 的 `--codegenopt:JitNoInline=1`。保存 train.xml 和对应 native/DeskKit.obj。单独使用 `--reachabilityinstrument` 会漏掉运行时记录开关，正常退出也未生成位图。
3. 仅替换基线便携 ZIP 中的主程序。在断网沙盒运行 run-offline.ps1 的 initialize 和 fresh-portable 两个阶段，复制来宾 DeskKitOffline/fresh-portable/reach.mprof 到独立输出。19:08:33 正常退出回写 95,487 B。训练版仅用于采样。
4. 在仓库根目录执行下列命令。两个位置传入同一份全流程位图，仅取命中并集，不区分启动阶段。输出 7,696 个无歧义命中，其中 3,857 个匹配普通 map。

```powershell
python -B tests/smoke/native-layout-order.py --baseline-map base.xml --trainer-map train.xml --object DeskKit.obj --startup reach.mprof --full reach.mprof --order observed.order
```

5. 取基线顺序和 observed.order 的并集，按 base.xml 中 MethodCode 的出现顺序输出 Name，每行一个，UTF-8 无 BOM、LF 换行。保留旧顺序中仍存在的 2,859 个符号，新增 1,078 个，新增代码 265,148 B。重新发布普通版本，输出 ordered.xml，执行以下检查。

```powershell
python -B tests/smoke/native-layout-order.py --baseline-map base.xml --candidate-map ordered.xml --order src/DeskKit.App/NativeLayout/win-x64.order --check
```

两版均含 19,148 个方法，前 3,937 个与候选顺序一致，顺序文件 SHA-256 为 4b9a1271a2b58ac949ba7a913a2001729cac9a3fe6267eb01e40c69e3b9622c0。产品工程没有打开插桩、关闭内联或删除方法。

## 同源便携包对照

19:09:43 使用临时普通版 ZIP 0e1f3c9f。首次操作主程序映像驻留 4,771,840 B，减少 503,808 B。合计从 27,000,832 降至 26,361,856 B，重启 24,641,536 B。升级正常退出与强杀分别为 24,727,552 和 24,854,528 B，各四组像素达标。首次操作仍超限。

## 分阶段排序复验

以第一轮 3,937 项顺序为前缀，余下方法先按名称排序，用 Python 3 的 random.Random(i).shuffle(tail) 对同一列表连续重排，i 从 1 到 8。八次均使用普通发布参数，以 IlcOrderFile 指定各自顺序并输出 XML map。逐个用 native-layout-order.py --check 检查全部 19,148 项。用 PDB 与 DbgHelp SymEnumSymbols 按方法名取 RVA，保存为 diag1 至 diag8 下的 enum.json。首组另用 SymFromName 逐项核对，完全相同。

19:17:32 断网来宾使用独立便携目录执行八次 fresh-portable 的首次操作段。诊断版 working_set_pages.py 仅为 deskkit.exe 记录驻留页相对映像基址的偏移 app_pages，输出分在 diag1 至 diag8。初始、组件、设置、搜索及静置分别取样。命中页只能推测局部性，不证明方法实际执行。cold.json 来自前一轮训练的 method_markers 与 hit_markers，取无歧义映射的方法，去除所有命中标记关联的方法，再与普通版方法取交集。共 7,211 项，其中 80 项因保留现有前缀而不后置。

隔离构建根目录保留 src/DeskKit.App/ordered.xml 和前缀版 NativeLayout/win-x64.order。执行 python -B tier-methods.py <构建根目录> <八组来宾输出根目录> <新的顺序文件>，其余各组数量依次为 832、1580、1448、1004、608、2608、7131。独立重放与候选文件 SHA-256 同为 2362f10ea848c9640d5777f335c976d280a5fb2f13cdd1488683e3e443085eff。非插桩候选的 XML map 检查通过。

19:21:51 [同源四版对照](evidence/native-order-comparison.json)，每版独立目录。ordered 是原 3,937 项，deferred 仅后置未命中方法，tiered 按阶段再排序，compact 在 deferred 上加 OptimizationPreference=Size 和 IlcFoldIdenticalMethodBodies=true。首次操作和重启均以 tiered 合计最低。仅采用排序，未调整方法折叠、编译优化等级或计量方式。临时 PDB 和诊断包均未纳入发布。

## 堆与驻留页复核

19:38:42 隔离诊断宿主在原始静置样本后读取 [堆记录](evidence/idle-heaps.json)。每行 values 依次是 GC.GetTotalMemory(false)、上次 GC 的已提交字节、堆大小、碎片字节、全代收集次数、线程池线程数、默认堆使用与提交、所有进程堆使用与提交。private 为实际驻留私有字节，biggest 是其中最大的几段。首行是默认策略，然后依次额外全代压缩、一次大对象压缩、HeapCompact 默认堆、全代压缩、时钟刷新、两秒后、再压缩。HeapCompact 减少了未驻留的提交量，但前四次额外干预共减少私有驻留 49,152 B。未采用额外强制回收。

19:42:12 单来宾四组便携诊断。为降低同页误判，在隔离工程用 DynamicDependency 保留临时 LayoutSpacer 的 2,697 个静态方法，每个对 ulong 执行 180 次乘 31 与常量异或，试编译长度 4,144 B。前缀 3,937 项不动。对其余未知方法用 Python 3 random.Random(200+i).shuffle 连续重排四次，每三项之后排入一个不执行的间隔方法，再按前述 SymEnumSymbols 与 QueryWorkingSet 口径记录五阶段数据。未命中的方法不删除。首次操作驻留交集从 4,010、2,516、1,971 收窄至 1,771 个。间隔方法只在诊断版，普通比较版本的 XML map 中均为 0 个。

在 19,148 项部署顺序中，对前缀后的 8,080 项稳定排序，先按首次四轮都驻留的阶段排序，未满足者按最后阶段驻留次数降序排。各阶段分别有 604、401、293、285、188 项。保持最后 7,131 项的原相对顺序。与当前普通版 map 对齐时过滤缺失符号，补回新符号。普通构建检查候选与基线方法集合相同，方法体均合计 3,446,688 B。

复现时，在 tier-methods.py 原命令末尾加 --refine <四组符号根目录> <四组来宾输出根目录> <当前普通版baseline.xml>。两阶段独立重建的顺序 SHA-256 为 2e47cc966408db7c6b71f785eb4835d6e60159e4bae0d199e9fdb0d661a69048，与工作树一致。19:44:43 [三版对照](evidence/cluster-comparison.json) 中 baseline 为上一轮顺序，cluster 为新顺序，lean 在新顺序上额外指定 OptimizationPreference=Size 和 IlcDehydrate=false。首次操作后分别为 25,600,000、24,961,024、25,165,824 B。仅采用 cluster 顺序，独立便携诊断不能替代双形态验收。
