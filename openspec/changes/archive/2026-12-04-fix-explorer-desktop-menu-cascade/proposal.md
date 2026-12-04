# 修复 Explorer 桌面级联展开

## Why

M3 3.7 的真实 Explorer 交互在 Windows Sandbox 读到 DeskKit 顶层菜单项，但 Explorer 返回空子菜单，实际左键也只关闭菜单。过往私有蜂巢能读到八个动词，无法覆盖 Explorer 是否识别级联。

## What Changes

为已有的命令子树登记显式链接，正常启动时修复同一可执行文件的旧注册。使用实际桌面鼠标、设置和便签窗口复验，关联 `2026-12-04-deliver-shell-integration` 的 3.7。
