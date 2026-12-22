## 1. 统一原生纵向滚动条

- [x] 1.1 完成共用绘制与接入，保留原生命中、滚动模型及高对比回退。
- [x] 1.2 执行严格 OpenSpec 验证和 Release 编译、产品 Native AOT 发布。
- [x] 1.3 从真实设置、编辑和提醒入口核对溢出列表、多行正文及组合框下拉列表，实拍并核对系统边框、文字和滑块，使用滚轮、键盘、端点、轨道和拖动到达首末项。
- [x] 1.4 核对短内容隐藏或禁用状态、高对比、缩放与焦点反馈，记录实际环境及未覆盖项。同步规格并归档。

## 完成记录

- 2026-12-22，初始分支基线 bcd60bf。提案五件套创建后运行 `openspec validate 2026-12-22-style-scrollbars --strict` 退出 0。
- `dotnet build src/DeskKit.App/DeskKit.App.csproj -c Release` 退出 0，0 警告、0 错误。共用滚动条实现已编译；主控接入真实入口后补做发布、截图和交互验收，再勾选对应任务。

## 主控集成与实拍

- dotnet build DeskKit.slnx -c Release 退出 0，0 警告、0 错误。dotnet publish src/DeskKit.App -c Release -r win-x64 -p:DeskKitBeta=true -p:Version=1.0.22-beta.8 -p:FileVersion=1.0.2208.0 退出 0，应用 SHA256 为 91DE78AD9222421832E761089BA79C17BD575D4CE799B3F8DA1A8785FF7FCB65。
- 主控串行执行 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration。base 与 approved 两轮宿主、来宾退出均为 0，残留进程 0。最初的 before 写图失败，改为来宾本地截图后集中复制。probe 在保存后沿用已重建的格子旧句柄且截图移走鼠标，已重新取句柄并保持指针，复跑 drag 通过。正式对照采用 base 与 approved。
- 规则首行索引依次为起始 0、滚轮 3、端点 2、轨道 5、复位 0、拖到底 10、拖回 0。核对短内容、长提醒、多行文本。ComboLBox 在列表批次接入。
- [实拍报告](../../../../docs/list-controls.html) 采用 Windows 11 沙盒 96 DPI 及系统高对比。125% 和 150% 是隔离副本字体与 DPI 模拟，未验物理高 DPI 与跨屏。
