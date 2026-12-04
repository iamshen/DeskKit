## ADDED Requirements
### Requirement: 刷新目录时保留文件选择
格子 SHALL 在当前目录快照更新后保留仍然存在的选中路径。
#### Scenario: 新项目改变排序
- **WHEN** 其他文件的变化使选中文件移至新的排序位置
- **THEN** 选中外观与键盘菜单继续指向该文件；该路径消失时清空选择
