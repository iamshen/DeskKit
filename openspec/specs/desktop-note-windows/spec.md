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
