## 1. 交付

- [x] 1.1 记录菜单和悬浮提示规范与实拍
- [x] 1.2 逐一核对报告截图、引用链接与适用范围。

## 主控验收

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.9 -p:FileVersion=1.0.2209.0 退出 0。本地验收构建 SHA256 为 44F7A2603D80B749F2C9151CB6D562233087065359402F41D4809D9BC9301A3F，未发布。
- 主控使用 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 串行执行。before、check、narrow 三轮宿主和来宾退出均为 0，启动器及客户端残留 0。最初 base 误把字符串拆作参数，second 来宾脚本解析失败，核实本轮客户端归属并关闭，均未作验收依据。
- 21 组前后对照、2 张窄窗实拍、4 组双档缩放模拟和 4 组高对比复核，共 56 张独立 PNG。用 Drawing.Image.FromFile 加载并核对仓库与本地报告的 60 个引用。
- [实拍报告](../../../../docs/menu-surfaces.html) 使用 Windows 11 沙盒。125% 和 150% 仅模拟菜单与提示尺寸，实际系统 96 DPI，未验物理跨屏。
