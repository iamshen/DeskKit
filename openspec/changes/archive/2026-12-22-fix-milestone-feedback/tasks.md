## 1. 交付

- [x] 1.1 修正倒数日输入反馈
- [x] 1.2 从月历打开倒数日，分别提交空名和不存在的日期。

## 验收

`dotnet build DeskKit.slnx -c Release` 退出 0，0 警告、0 错误。`dotnet publish src/DeskKit.App -c Release -r win-x64` 公测参数 Native AOT 成功。主控通过 `pwsh -NoProfile -File scripts/run-sandbox.ps1 -Configuration artifacts/dialogs-1222/after.wsb` 运行，启动器与来宾均为 0，残留进程 0。Windows 沙盒浅色、96 DPI，未验多屏及高 DPI。实拍见 docs/dialog-audit.html。

月历 → 倒数日。原版空名含英文参数名，现只显示中文，名称重新聚焦。无效日期 2027-02-30 被选中，名称保留。
