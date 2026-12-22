# 2026-12-22-fence-item-ownership
## Why
2026-12-22 用户反馈新建普通格与桌面显示完全相同的文件。普通格共用桌面目录且没有区分图标归属，需要让用户能够独立收纳图标并在重新启动后保持布局。
## What Changes
新格为空，跨格拖动保存虚拟归属，解散释放，映射目录保持 Shell 行为。
## Capabilities
### New Capabilities
- fence-item-ownership
### Modified Capabilities
无。
## Impact
Core 布局、App 视图和 Shell 拖放。
