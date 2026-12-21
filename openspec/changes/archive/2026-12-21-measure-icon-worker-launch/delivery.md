# 交付

提交信息 perf(icons): avoid console encoding detection for binary worker pipes

## Native AOT 分配对照

Windows 11 22631.3296、SDK 11.0.100。独立探针运行 144 个父进程，每个启动八次自身，输入为中文和补充平面字符组成的路径，输出为二进制整数。GC.GetAllocatedBytesForCurrentThread 只包围 Process.Start。对照 120 和 216 个环境变量、额外 0 和 24 个等待进程。各组八轮结束时父进程句柄数稳定，子进程均返回 0。变量和等待进程数量未改变稳态结论。[原始矩阵](probe/results.csv)

| 父进程控制台设置 | 默认双向 B | 仅显式输入 B | 仅显式输出 B | 两端无 BOM UTF-8 B | 两端 Latin1 B |
| --- | ---: | ---: | ---: | ---: | ---: |
| 继承 | 22,296 | 22,240 | 22,240 | 22,184 | 22,176 |
| DETACHED_PROCESS | 46,976 | 46,856 | 22,304 | 22,184 | 22,176 |
| CREATE_NO_WINDOW | 47,032 | 46,912 | 22,304 | 22,184 | 22,176 |

表中为第八次调用。DETACHED_PROCESS 双管首次默认 49,944 B，显式 UTF-8 为 24,888 B。该模式稳态无重定向 616 B，仅开输入默认 9,352 B、显式 9,232 B，仅开输出默认 38,240 B、显式 13,568 B。高额差异来自默认输出编码路径。选用与协议一致的无 BOM UTF-8，避免标准输入包装器产生前导字节。产品仍经 BaseStream 读写，750 ms 空闲退出、2 s 请求超时和重试策略保持原值。

## 真实图标进程

在 ab1aca7 加本案的独立诊断版中，复用进程后写入前让它退出。默认启动 46,976～47,992 B，显式编码 22,184～23,816 B。分别触发 5 和 6 次 IOException 重试，均收到五个完整图标。预取和后台刷新可各发起一次请求。[默认](probe/default.txt) [显式](probe/utf8.txt)

清洁候选在含中文和 emoji 的真实路径上交替强杀和等待自然退出。十次图标哈希相同，热态管道五个，空闲恢复为三个，子进程关联句柄归零。探针初版过早捕获尚未显示的窗口，且对 Windows 误用了退出码 1，已改为等待实窗可见并对目标子进程使用退出码 17。总句柄数曾从 290 升至 293，首次加载后另有一条常驻管道，因此直接核对每次启动新增的两条管道与对应进程句柄。[初版产品句柄](probe/check.txt) [整合 8a2cd1f 后复验](probe/integrated.txt)

## 挂载与构建

193dca4 加本案三轮最慢实际像素 192.9567 ms。整合 ab1aca7 后，正常、强杀、正常三轮合计工作集 21,213,184／21,159,936／21,176,320 B，首次可用 209.06／211.91／215.89 ms，最慢实际像素 193.8995 ms，守护退出均为 0。两组使用 1.0.14 CLI、候选原生 App 和守护，安全挂载单映射格，四种冷暖文件和目录实际状态通过。分配下降尚未体现为稳定的工作集下降。[首组三轮](initial-193dca4.jsonl) [整合三轮](host-22631.jsonl)

整合 8a2cd1f 后执行 dotnet publish src/DeskKit.App -c Release -r win-x64 --no-restore 退出 0，原生 SHA256 为 C215386DD10DCC7316178789CC19F4F460012C0ECC5F17D27F1B23F8B15C4A7D。dotnet test -c Release --no-restore 退出 0，共 57 项通过。

## 复跑

从仓库根将案内 probe 复制到临时目录，令 $probe 指向副本，$app 指向发布的 DeskKit.exe，$cli 指向正式 CLI。诊断注入脚本只在本案独立副本运行，重新发布到单独目录，分别设置 ICON_DEFAULT 为 1 和 0 并运行 retry.py 指向诊断程序。

~~~powershell
dotnet publish "$probe/src/Launch.csproj" -c Release -r win-x64 -o "$probe/pub"
python -B "$probe/run.py"
python -X utf8 -B "$probe/check.py" $app
python -X utf8 -B tests/smoke/minimal-fence-residency.py --scope host --app $app --cli $cli --rounds 3 --default-only --measure-refresh --output "$probe/host.jsonl"
~~~
