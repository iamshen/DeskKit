# 设计
使用 Toolhelp 固定大小的原生进程快照条目，在原生缓冲区按不区分大小写的可执行名筛选，随后给当前 Explorer 和命中候选做同会话校验。Explorer 优先复用既有模块快照，其他进程沿用原有公司、产品、命令行和 Fences 模块判定。原生快照或会话接口失败时丢弃半完成结果并恢复托管扫描。

主机和来宾均三对交替，逐对切换基线和候选顺序，均保持默认开启扫描、一个 12 文件映射格、同一管道和真实恢复守护。来宾对两套完整 MSI 分别实际安装，清理两次测量间的安装与数据，再从正常入口启动。通过实际安装后的合成进程和正常退出／强杀恢复分别验证分类与生命周期。

原生协议参考 [Process32FirstW](https://learn.microsoft.com/en-us/windows/win32/api/tlhelp32/nf-tlhelp32-process32firstw) 和 [PROCESSENTRY32W](https://learn.microsoft.com/en-us/windows/win32/api/tlhelp32/ns-tlhelp32-processentry32w)。
