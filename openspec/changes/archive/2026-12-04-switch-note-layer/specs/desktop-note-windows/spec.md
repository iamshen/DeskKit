## ADDED Requirements

### Requirement: 便签桌面层级

正常桌面宿主 SHALL 支持按张在嵌入桌面层和窗口置顶间切换，并 SHALL 在重启后恢复选择。

#### Scenario: 独立切换层级

- **WHEN** 用户通过便签系统菜单切换嵌入与置顶
- **THEN** 所选便签进入对应的原生窗口层级，正文、窗口展开位置、透明度与其他便签保持原状
