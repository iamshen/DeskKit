# search-drawing-residency Specification

## Purpose

快捷搜索使用软件 Direct2D 目标和按需创建的单行文字格式绘制当前结果，减少列表打开时以及搜索窗口关闭后的工作集，同时保留原生选中态与文字可读性。

## Requirements

### Requirement: 搜索绘图资源按需使用
桌匣 SHALL 只为快捷搜索列表创建其绘制单行结果所需的资源，并在窗口关闭后释放。

#### Scenario: 搜索本地待办
- **WHEN** 快捷搜索展示匹配的本地待办后关闭
- **THEN** 用户可查看并选择该结果，搜索窗口销毁，绘图资源被释放。
