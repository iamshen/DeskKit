## Context

输入持有父进程存活信号，输出承载 WIC 像素。

## Decisions

分离同一无控制台 Native AOT 宿主每次启动前后托管分配，按二进制内容、取消与句柄验证。保留标准输入 EOF 协议。
