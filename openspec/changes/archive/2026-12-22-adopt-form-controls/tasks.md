## 1. 交付

- [x] 1.1 将统一控件应用到设置和原生表单
- [x] 1.2 从设置、提醒和编辑入口实拍，核对焦点、关闭及可见控件边界。

## 主控集成与实拍

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.1 -p:FileVersion=1.0.2201.0 退出 0，发布程序 SHA256 为 0305F70C7F0049BA792E6A9C695C0E58C58FF719778EDB0B3B03D527F6AB9896。
- 主控通过 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 串行运行 before、after、final、check、verify 各轮 wsb。宿主和来宾退出均为 0，残留进程 0。check 的单个缩放参数被展开成字符，未采纳该轮模拟数据。verify 以独立参数重跑两档规则窗口。使用各控件最后一次有效实拍。
- 初次照片发现规则标签、待办清单与月历部分边缘交叠，修复后逐一检查 81 份矩形记录，同级可见控件相交及越界均为 0。排除可编辑组合框内嵌 Edit。拍摄 38 组前后、23 组模拟缩放、6 组系统高对比，128 个 PNG 文件、134 个引用及目录锚点均可用。
- [实拍报告](../../../../docs/controls.html) 在 Windows 11 沙盒 96 DPI 拍摄，125% 和 150% 为隔离构建排版模拟，未验物理高 DPI 与跨屏。
