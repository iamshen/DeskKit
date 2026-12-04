## ADDED Requirements

### Requirement: 真实前台切换关闭快捷搜索
DeskKit SHALL 在键盘焦点从搜索输入框或列表转移到其他应用时销毁快捷搜索窗口。

#### Scenario: 外窗接收输入
- **WHEN** 用户打开搜索并点击其他应用的顶层窗口
- **THEN** 原搜索 HWND 销毁，用户能再次呼出搜索。
