## 1. 实现与验收

- [x] 1.1 创建公共原生按钮、复选框绘制实现，保留原生状态和 DPI 换算。
- [x] 1.2 严格校验提案、复核局部编译及主控集成构建，执行适用的 Native AOT 发布。
- [x] 1.3 从真实入口打开设置页及短表单，核对主次按钮、复选框、状态及不同 DPI 的截图。
- [x] 1.4 通过鼠标和键盘验证主次命令、默认/取消、复选框选中及禁用、可访问名称，核对高对比回退，记录未覆盖条件。
- [x] 1.5 主控审阅差异、同步规格并归档。

### 局部编译记录

- `openspec validate 2026-12-22-style-action-controls --strict` 退出 0，`openspec status --change 2026-12-22-style-action-controls` 五件套齐全。
- .NET SDK 11.0.100，临时公共绘制接口存根配合 `dotnet build src/DeskKit.App/DeskKit.App.csproj -c Release` 退出 0，0 个警告、0 个错误。存根构建后已删除，待主控从真实公共绘制入口集成编译、发布及实拍。

## 主控集成与实拍

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.1 -p:FileVersion=1.0.2201.0 退出 0，发布程序 SHA256 为 0305F70C7F0049BA792E6A9C695C0E58C58FF719778EDB0B3B03D527F6AB9896。
- 主控通过 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 串行运行 before、after、final、check、verify 各轮 wsb。宿主和来宾退出均为 0，残留进程 0。check 的单个缩放参数被展开成字符，未采纳该轮模拟数据。verify 以独立参数重跑两档规则窗口。使用各控件最后一次有效实拍。
- 按钮层单独构建退出 0。保存悬停和 BM_SETSTATE 按下实拍，向复选框发送鼠标按下与松开后勾选由 1 变 0，从属项 enabled 0，空格后变回 1。取消按钮鼠标消息、Esc 关闭设置及 Enter 确认提醒均返回 True。沙盒 SPI_GETHIGHCONTRAST 读回 1。MSAA 前后两个按钮角色 43、两个复选框角色 44，名称及状态相同。PowerShell 的 UIA 直接查询两版均返回 Pane，未做完整读屏验收。
- [实拍报告](../../../../docs/controls.html) 在 Windows 11 沙盒 96 DPI 拍摄，125% 和 150% 为隔离构建排版模拟，未验物理高 DPI 与跨屏。
