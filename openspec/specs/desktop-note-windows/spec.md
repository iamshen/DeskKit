# desktop-note-windows Specification

## Purpose

让 DeskKit 用户从托盘创建独立便签，在桌面编辑正文和粘贴截图，重启后从本地继续看到原来的便签、图片和窗口位置。

## Requirements

### Requirement: 独立桌面便签编辑与恢复
DeskKit SHALL 从托盘新建多张独立的原生便签，提供有可访问名称的正文编辑框，并保存内容、窗口几何和显示器。

#### Scenario: 新建多张便签再重启
- **WHEN** 用户分别编辑并移动两张便签后关闭或重启 DeskKit
- **THEN** 便签从相同数据目录恢复对应正文、窗口大小和显示器位置

### Requirement: 截图粘贴与图片浏览
DeskKit SHALL 接收常用剪贴板图片格式，保留原图，并按视口尺寸降采样显示。

#### Scenario: 粘贴后重开
- **WHEN** 用户将截图粘贴到便签后退出并重新打开 DeskKit
- **THEN** 便签继续显示原图的缩放预览并支持查看较大的图像

### Requirement: 从标题栏一键切换便签配色
DeskKit SHALL 在便签标题栏提供可访问的配色按钮，依次切换规定的六个色系，并按当前 Windows 浅深主题绘制。

#### Scenario: 切换当前便签再重启
- **WHEN** 用户点击或用键盘激活某张便签的配色按钮并重启 DeskKit
- **THEN** 该便签恢复所选色系，其他便签保持各自配色和内容

### Requirement: 单张便签应用和保存不透明度
DeskKit SHALL 支持从便签系统菜单调整该便签的 0–100% 不透明度、取消修改及重启恢复。

#### Scenario: 重新打开全透明便签
- **WHEN** 用户从快捷搜索明确打开一张 0% 不透明度的便签
- **THEN** 该便签显示不透明度对话框，用户可以恢复其可见性

### Requirement: 便签正文字号可独立调整
桌面便签 SHALL 以 96 DPI 为基准提供 12 至 20 px 正文字号，默认 14 px，并独立保存。

#### Scenario: 选择字号后重新启动
- **WHEN** 用户更改一张便签字号后重启
- **THEN** 这张便签恢复所选字号，其他便签维持原值。
