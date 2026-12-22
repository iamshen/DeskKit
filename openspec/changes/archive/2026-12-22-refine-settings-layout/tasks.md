## 1. 细化设置表单布局

- [x] 1.1 对照 DESIGN.md 与六页截图调整原生控件的排版和分组。
- [x] 1.2 OpenSpec 严格验证并构建产品。
- [x] 1.3 主控从真实入口检查六页截图、缩放、原生交互与状态，记录覆盖及未验证项。
- [x] 1.4 主控审阅差异、同步规格并归档。

## 实施证据

已对照 docs/images/window-frames/after/settings*.png 六页，实施原生控件布局。openspec validate 2026-12-22-refine-settings-layout --strict 退出 0；dotnet build src/DeskKit.App/DeskKit.App.csproj -c Release --no-restore --nologo 退出 0，0 警告、0 错误。

## 主控复核

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish 分别构建 src/DeskKit.App 与 src/DeskKit.Cli，使用 -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.1 -p:FileVersion=1.0.2201.0，Native AOT 均退出 0。
- pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration 分别运行 after.wsb、final.wsb、approved.wsb。主机均退出 0，残留进程均为 0。来宾依次为 0、2、0。中间轮次的文件选择器未能稳定导出，改用隔离目录预置的两份 JSON，经原生文件名控件打开，最后一轮通过。
- 托盘进入六页后关闭，三个档位均记录 closed True。125% 模拟发现标题与首个开关矩形相交 1 px，标题缩至 13 DLU 后，六页和提醒共 27 个样本两两核对可见控件矩形，未见相交或超出窗口。另实拍规则列表和新建、编辑入口。
- [实拍对照](../../../../docs/interiors.html) 使用 Windows 11 沙盒浅色 96 DPI。125% 与 150% 只模拟设置与提醒的应用布局。真实高 DPI、完整读屏及高对比未验。
