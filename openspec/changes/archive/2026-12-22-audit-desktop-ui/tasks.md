## 1. 记录桌面界面一致性审计

- [x] 1.1 按 DESIGN.md 记录操作路径、截图、代码依据、问题影响、分批提案与未覆盖项。
- [x] 1.2 核对实拍、链接及 OpenSpec 全量校验。

## 完成记录

- Windows x64，.NET SDK 11.0.100。基线 ffe38fe，后续主线交付流程修改无产品差异。依次核对 DESIGN.md、正式规格、现有三项活动提案与 13 个子案。涉及修复的实际验收见各子案。
- dotnet build DeskKit.slnx -c Release 0 警告 0 错误，dotnet test DeskKit.slnx -c Release --no-build 74/74，应用与 CLI win-x64 Native AOT 发布退出 0。原生菜单 DLL 编译与隔离注册测试退出 0。
- 在 Windows Sandbox 使用隔离数据复验。早期发现夹具复制顺序、对话框读值、菜单高亮、格子重建后旧句柄和便签滚动断言问题，分别修正后统一重跑。最终 pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration final.wsb 返回 0，23 个用例全部退出 0、状态 PASS，启动器和客户端均已退出。note-preview.py 用首末内容像素复验，note-preview-checklist.py --physical 实测定位并切换末项、撤销、重开。未验证项见 docs/ui-audit.md。
- Python 检查 DESIGN、审计报告和子案共 72 处相对链接均可解析。归档前 openspec validate --all --strict 返回 0，129/129。
