## Context

待办使用按需创建的原生对话框。便签已证明原生嵌入和显示器选择能力。

## Decisions

复用 Explorer 子窗口挂载和选屏对话框。待办窗口选项存入现有 settings.json 的 widgets.todo_window，其他设置继续保留。层级、显示器和坐标的共用逻辑可供月历复用。

## Goals / Non-Goals

保留待办正常打开、关闭释放、待办编辑和搜索。暂时缺屏时回退主屏，且保留绑定身份和目标坐标。
