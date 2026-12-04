## Context

6f89852 的实际格子预览超过 25 MB 工作集。K32QueryWorkingSet 表明，驱动映像、Windows Shell 图标处理器和 COM 代理所占驻留空间显著大于单个格子的像素缓冲。Windows 工作集包含共享映像页和私有数据，测量同时报告 Private Bytes。

## Decisions

- 呈现完成后由 Windows 保留最后一帧。一秒没有新帧时，在窗口线程释放 Direct2D 目标、DIB、设备相关位图、独立 DirectWrite 工厂及动态加载的 System32 绘图库。交互或更新按需重建同一硬件绘制路径。
- 原生图标仍通过同样的 Shell 查询（含覆盖图标标记）。图标查询在同一 exe 的短生命周期子进程批量执行，以匿名管道返回预乘像素，避免仅用于图标的 Shell 扩展和 COM 代理继续占用主进程。主进程保留当前可见范围的像素，只在缺失时查询。子进程短时间复用，750 ms 无请求时退出。首次批量取图与 D2D 设备初始化并行。
- 校验脚本在同一台计算机、同一组临时输入、同一启动脚本下采样独立格子进程。直接读取 WorkingSet64 和 PrivateMemorySize64，确认静置后子进程数，捕获选中更新后的实际 HWND 像素并再次进入静置。硬件路径由 Direct2D 强制硬件目标成功返回确认。

## Risks / Trade-offs

重建 GPU 资源与重新加载 Shell 图标带来实际延迟。2 秒测试区间用于观察资源释放后值，产品全功能还须加算恢复守护并分别采样。Win11 24H2+ 和非本机显卡待独立确认。

[Windows 工作集定义](https://learn.microsoft.com/windows/win32/memory/working-set) · [UpdateLayeredWindow](https://learn.microsoft.com/windows/win32/api/winuser/nf-winuser-updatelayeredwindow)
