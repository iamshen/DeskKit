# 恢复 Native AOT 布局探针采页导入

归档探针从 `working_set_pages.py` 直接读取 `QueryWorkingSet` 绑定和模块归因。原映像布局实验的两个 Native AOT 发布物、CLI 和夹具覆盖均沿用。

在 Windows 11 22631 x64，对照原归档的 SHA-256 核对两份发布物后，运行 `python -X utf8 -B tests/smoke/aot-image-layout.py --baseline <DeskKit.exe> --candidate <DeskKit.exe> --cli <deskkit-cli.exe> --output <output.jsonl> --rounds 1`。两个实际宿主通过安全挂载，真实文件格及按需窗口完成规定交互，两轮均正常退出且守护正常结束。没有改变本机原生桌面图标偏好。

| 发布物 | 首次主 EXE | 四窗主 EXE | 最终主 EXE | 四窗宿主与守护合计 |
| --- | ---: | ---: | ---: | ---: |
| 基线 | 4,501,504 B | 5,177,344 B | 5,140,480 B | 35,647,488 B |
| 候选 | 4,476,928 B | 5,144,576 B | 5,111,808 B | 35,897,344 B |

三阶段每份记录都有非零的 `.text` 和 `.rdata` 驻留。主 EXE 各区段之和逐项与共享模块的主程序归因一致，进程合计也等于独立读取的宿主及守护之和。此单对用于验证探针恢复。[逐阶段采样](mounted-pair.jsonl)
