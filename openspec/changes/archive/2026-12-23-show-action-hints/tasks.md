## 1. 交付

- [x] 1.1 为桌面图标按钮提供悬浮提示
- [x] 1.2 逐个停留格子、便签、待办、月历按钮并移出，核对提示与当前名称及关闭状态。

## 主控验收

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.9 -p:FileVersion=1.0.2209.0 退出 0。本地验收构建 SHA256 为 44F7A2603D80B749F2C9151CB6D562233087065359402F41D4809D9BC9301A3F，未发布。
- 主控使用 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 串行执行。before、check、narrow 三轮宿主和来宾退出均为 0，启动器及客户端残留 0。最初 base 误把字符串拆作参数，second 来宾脚本解析失败，核实本轮客户端归属并关闭，均未作验收依据。
- 格子 5、待办 3、月历 4、便签 3 个图标停留后显示当前名称，移出后四组提示窗口均为 0。350、228 和 240 像素宽的格子复核视图提示或设置按钮，点击弹出菜单后提示数为 0。高对比另验格子长提示。
- [实拍报告](../../../../docs/menu-surfaces.html) 使用 Windows 11 沙盒。125% 和 150% 仅模拟菜单与提示尺寸，实际系统 96 DPI，未验物理跨屏。
