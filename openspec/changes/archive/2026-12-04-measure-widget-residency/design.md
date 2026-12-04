采用 Windows GetProcessMemoryInfo 的 WorkingSetSize 逐项记录总驻留；同一进程先测初始空闲，再打开组件、关闭等待五秒，避免工作集修剪。
