# 验收
- [x] 1.1 构建、测试与 AOT 双程序图标检查
- [x] 1.2 验证实际窗口并更新公测链接

Windows x64 基线 0bd0e98。dotnet build -c Release -p:DeskKitBeta=true 返回 0，0 警告。dotnet test -c Release --no-build 通过 72/72。scripts/release.ps1 v1.0.22-beta.2 生成 Native AOT ZIP 和 MSI，tests/smoke/app-icon.py 验证两份 EXE 的十帧均通过。

断网 Windows 沙盒内从便携包托盘发出 12、10、7、9、61，分别打开设置、月历、待办、便签、更新提示。通过 WM_GETICON 或窗口类读取图标句柄，GetIconInfo 取彩色位图宽度，见 [结果](sandbox.txt)。96 DPI 下所有样本均有 16/32 两种图标，托盘、桌面观察窗口与主程序内窗口共享同一对句柄。来宾宿主退出 0，run-sandbox.ps1 返回 0，沙盒进程清零。未逐一触发所有错误提示或多 DPI 场景。README 的版本与两个资产链接已对齐。
