## ADDED Requirements

### Requirement: 切换格子材质
DeskKit SHALL 在外观设置中支持在亚克力和半透明纯色之间切换，通过实际壁纸模糊实现亚克力效果并保留设计色。

#### Scenario: 保存亚克力材质
- **WHEN** 背景可用且用户在外观设置保存亚克力
- **THEN** 已开启的格子使用与显示位置对齐的模糊背景，标签、文本与图标保持清晰

#### Scenario: 使用纯色或无法读取壁纸
- **WHEN** 用户选择纯色或 Windows 壁纸不可用
- **THEN** 格子通过现有透明合成显示主题色
