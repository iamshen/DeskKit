## Why
便签可以粘贴图片，但用户从资源管理器拖入本地图片时没有接收方。需要支持标准文件拖放，使拖入后的原图也能恢复、放大和另存。

## What Changes
便签窗口注册 OLE 文件拖入目标，复制本地图片并复用已有附件显示机制。

## Capabilities
新增 note-image-drop。

## Impact
Shell、Widgets、App 和本地冒烟。
