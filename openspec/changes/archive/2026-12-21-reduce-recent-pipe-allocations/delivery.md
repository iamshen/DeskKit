# Recent 读取器标准输出分配

提交信息 perf(search): specify UTF-8 for Recent worker output

## 实测

宿主启动系统 Recent 子进程需要取得 StandardOutput.BaseStream。设置 StandardOutputEncoding 与实际 UTF-8 JSON 协议一致，避免构造文本读取器时查找系统默认输出编码。底层字节流、输入编码、超时及终止顺序沿用原实现。

基于 ab1aca7 的同一 AOT 诊断 WinExe 在临时目录创建 128 个真实 .lnk，指向中文目标文件。按默认、UTF-8、UTF-8、默认顺序各启动一个宿主，在快捷搜索按文件名校验结果，关闭后再开八次。36 次 GetConsoleWindow 均为 0。仅在同步 Process.Start 前后读取调用线程分配差，落盘在测量后。两次首次分配均由 53,720 降至 28,784 B，后续最常见值由 50,976 降至 26,304 B。此数值是启动调用的托管分配，不代表工作集差额。[分配和句柄明细](diagnostic.jsonl)

无插桩候选首次查询前管道 0，初始化后为 1，再做八次实际搜索仍为同一条 892，新增管道为 0。全部类型句柄合计由 174 至 185，本案仅验证管道。独立 recent-worker.py 读出 128 个目标及时间戳，暂停读取器后关闭搜索能取消，超时可见本地历史，子进程到期自行退出。[实窗](product.jsonl) [回退](clean-worker.txt)

第一次从旧文件还原源码时，旧时间戳使增量发布复用了诊断版，SHA 与诊断包相同。丢弃该产品样本，更新源文件时间后重新生成原生代码并完整重测，验证独立摘要和无探针日志。[重新发布](clean-build.txt)

## 复跑

在 11.0.100 SDK 下执行 dotnet publish src/DeskKit.App -c Release -r win-x64 -o <根目录>/clean。无插桩 EXE SHA-256 为 50B5CA5B201A543208178F3EFF2C424ED97F728D8C18E61D9BB1A7906CB9DA76。从 ab1aca7 独立树应用 [诊断补丁](probe.patch)，发布到同根的 diagnostic，摘要 F20F1F88E8DEF089D5113C8A503E19C264C9FEC4AC9FD491787099D2B8D242DD。在仓库根用 Python 3.13 运行 [compare.py](compare.py) <根目录> diagnostic 和 product 两种模式，输出为新文件。运行 python tests/smoke/recent-worker.py --app <根目录>/clean/DeskKit.exe。

链接当前产品读取器的隔离 Native AOT 错误夹具分两组执行 4 次。写前关闭输入管道时按 IOException 返回空结果，主动取消时上抛 OperationCanceledException。两组管道总数均稳定为 4、4、4、4。运行 python edges.py <新 JSONL> 及 dotnet test DeskKit.slnx -c Release，均退出 0，57 项通过。[错误夹具](edges.py) [原始观测](edges.jsonl) [测试](tests.txt)
