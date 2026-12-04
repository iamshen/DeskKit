# 双击桌面空白切换格子
提案名称：2026-12-04-toggle-desktop-fences
创建日期：2026-12-04
## Why
格子覆盖文件后，用户需要暂时看到完整壁纸，并且能够通过相同的桌面手势恢复视图。操作应遵循用户保存的双击设置，并与原生图标恢复生命周期兼容。
## What Changes
接管期间，仅对桌面原生空白区域的双击切换同一会话的格子可见性。尊重 layout.json 的 double_click_hide_icons 开关。
## Capabilities
desktop-fence-visibility
## Impact
App、桌面宿主与隔离测试。
