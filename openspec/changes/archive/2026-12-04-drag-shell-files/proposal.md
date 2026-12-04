## Why
格子能够打开和浏览文件，但用户仍需从资源管理器再次定位文件才能拖入浏览器或其他目标窗口。利用系统文件数据对象可保持真实路径和跨应用协商语义。
## What Changes
格子项目达到系统拖动阈值时启动标准 OLE 文件拖放，保留标题移动、标签拖动、双击打开和取消。
## Capabilities
### New Capabilities
- shell-file-drag
### Modified Capabilities
## Impact
Host 文件命中、Shell 拖放实现、App 正常入口。
