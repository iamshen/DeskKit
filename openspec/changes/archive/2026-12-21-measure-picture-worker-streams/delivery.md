# 图片便签解码进程管道

提交消息为 perf(notes): skip console encoding detection for binary picture replies

## 取舍

仅设置 StandardOutputEncoding 为 Encoding.UTF8。父进程从 BaseStream 读取两个整数和 BGRA，文本包装器不参与协议。标准输入以关闭写端传达取消。

| 启动设置 | 首次分配 B | 后续每次 B |
|---|---:|---:|
| 默认 | 49720 | 46976 |
| 仅输入无 BOM UTF-8 | 49696 | 46952 |
| 仅输出 UTF-8 | 25048 | 22304 |
| 双端 | 24760 | 22280 |

在 ab1aca7 同一无控制台 Native AOT 诊断程序内，每组新开父进程，位于 Process.Start 前后的当前线程托管分配包含编码选项赋值。单设输出每次省 24,672 B。双端后续仅再省 24 B。此处测量分配量，M5 静置工作集另测。

## 复核

- 在 ab1aca7 独立副本执行 git apply --unidiff-zero 应用 [诊断补丁](probe.patch)，dotnet publish src/DeskKit.App -c Release -r win-x64，随后从仓库根运行 python -X utf8 -B 加 [分组探针](probe.py) 与发布 EXE 路径。四组各 16 次完成，包括 10 次成功、3 次损坏图像、3 次子进程启动后取消。40 次真实 WIC 读取均得到同一像素散列。每次完成时实际输入流不可写、输出流不可读，子进程句柄已释放。每组全程仅观测到同一管道句柄，未随次数增加。[逐次证据](rows.jsonl)
- 产品版使用同一发布命令。运行 [协议探针](protocol.py) 加 EXE 路径，读取图片头后关闭父进程输入写端，子进程返回 1。读取端中途关闭时子进程退出 0，两次完整解码像素相同。[记录](protocol.txt)
- 运行 [预览探针](reopen.py) 加产品 EXE 路径，使用临时文件输入，真实剪贴板未参与。重启三次，首次插入后两次读取已存 PNG。共 27 次窗口像素读回，含 24 次原图与正文切换，两个色区均出现，各轮管道句柄稳定，正常退出 0。[窗口记录](reopen.jsonl)
- dotnet test DeskKit.slnx -c Release 共 57 项通过。[结果](tests.txt)
