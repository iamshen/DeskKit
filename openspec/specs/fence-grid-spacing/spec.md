# fence-grid-spacing Specification

## Purpose

用户可从标题菜单为当前格子的文件单元增加空白，使图标之间留出更多空间。图标大小、格子默认几何与紧凑列表布局各自保持独立，命中检测与绘制使用相同步长。

## Requirements

### Requirement: 可设置网格间距
图标网格 SHALL 提供可持久化的额外单元间距，保留图标尺寸和默认设计几何。

#### Scenario: 增加单元间空白
- **WHEN** 用户选择 8 DIP 额外间距
- **THEN** 相邻图标单元之间保留 8 DIP，空白区域不激活文件，重启后仍使用所选间距。
