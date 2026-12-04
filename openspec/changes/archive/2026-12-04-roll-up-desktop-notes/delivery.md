## Commit

- `feat(widgets): 卷起和自动隐藏桌面便签`

## Evidence

- Windows 11 22631，x64，.NET SDK 11.0.100；`dotnet publish src/DeskKit.App -c Release -r win-x64` 成功生成原生 DeskKit.exe。
- `python -X utf8 -B tests/smoke/note-rollup.py` 在独立预览窗口和临时数据库验证两张便签状态独立、收起时标题与配色保留且正文隐藏、展开保持完整位置和尺寸、顶/左/右 4 DIP 区域和真实 `WindowFromPoint` 命中、悬停后延迟展开、SQLite 与重启恢复。
- `python -X utf8 -B tests/smoke/note-opacity.py` 与 `pwsh -NoProfile -File tests/smoke/fence-rollup.ps1` 复验透明度和共用贴边逻辑。
- 此会话的输入桌面拒绝读取物理光标。冒烟用原生窗口消息触发指针进入与离开，Windows 独立完成窗口区域和命中检测。24H2+ 实体指针、跨 DPI 和多屏复验由 M4 父案跟踪。
