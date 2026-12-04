# 交付

提交消息：build: make native watchdog builds reproducible

运行 src/DeskKit.Host/Native/build-watchdog.cmd，两个不同的临时输出目录分别得到 SHA-256 546E4664D1256F4CB55EC4756754E11AFE70413CECA880ACCB780CC45D84A9E2。dumpbin /headers /loadconfig 显示 x64、repro、Security Cookie、Guard CF 三个函数和 Guard Flags 00017500。
将该 Guard 与既有 a54ed82 的 win-x64 Native AOT 宿主放到临时目录，执行 tests/smoke/icon-watchdog.ps1 -Published：release exit=0，crash exit=0，corrupt exit=1，wrong-owner acknowledged=False。此次隔离冒烟验证握手和恢复协议。
