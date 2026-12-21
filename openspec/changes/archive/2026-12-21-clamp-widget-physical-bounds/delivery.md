# 分数缩放的物理边界
提交 fix(widgets): clamp scaled windows to physical work area edges

dotnet run --project tests/smoke/widget-placement -c Release 链接真实 WidgetMonitor，使用模拟屏幕。旧代码 150% 工作区 (-1920,-1080,1919,1039) 右下边界为 (-1,-41)，321 DIP 的窗口实际 (-482,-522,482,482)，右下为 (0,-40)，超界各 1 px，退出 -532462766。修复后改用 FenceMonitor.WorkBounds，尺寸和位置先转物理像素再限制。原命令退出 0，100%～200% 五档缩放、负坐标、工作区偏移、放不下的大窗口、位置回读、固定设备缺席与返回共 150 组通过。

SDK 11.0.100，dotnet publish src/DeskKit.App -c Release -r win-x64 退出 0，SHA256 D59E4BFC31DE992ABA73FC9BE6EAD7C70B22E47D769E146EE8704AD5D186F86E。dotnet test DeskKit.slnx -c Release 57/57。Windows 22631 运行 python -X utf8 -B tests/smoke/ 下 note-monitor.py --mounted、note-layer.py、widget-panel-window.py 和 widget-panel-window.py --calendar 均退出 0，验证实际选屏、取消、离线回退、重启、Explorer 层级和置顶。未执行物理双屏和热插拔。
