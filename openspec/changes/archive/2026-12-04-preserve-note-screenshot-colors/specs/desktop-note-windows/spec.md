## MODIFIED Requirements

### Requirement: 截图粘贴与图片浏览
DeskKit SHALL 接收常用剪贴板图片格式，保存原始像素，并按视口尺寸降采样显示。

#### Scenario: 粘贴后重开
- **WHEN** 用户将截图粘贴到便签后退出并重新打开 DeskKit
- **THEN** 便签继续显示原图的缩放预览并支持查看较大的图像

#### Scenario: Windows 合成带重复位掩码的截图
- **WHEN** 截图在系统剪贴板包含带重复 RGB 掩码的 CF_DIBV5 和对应的经典 DIB
- **THEN** 保存的原图以已校验的实际像素起点解码，像素与剪贴板一致
