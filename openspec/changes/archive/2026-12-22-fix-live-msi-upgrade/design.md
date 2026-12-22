## Decisions
在 CostFinalize 后、InstallValidate 前按路径与 PID 识别桌面宿主，发 WM_CLOSE，等待原进程句柄。拒绝忙碌窗口或不确定状态，不强杀。用私有 MSI 属性记录退出，InstallFinalize 成功后异步启动。
## Risks
升级失败时旧程序可能需要手动重开。使用离线沙盒及独立目录。不改旧包。
