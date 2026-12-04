## ADDED Requirements

### Requirement: 便签图片同视口复用
DeskKit SHALL 复用当前便签为同一图片、相同像素视口和相同 DPI 已生成的预览，并在图片或视口变化时更新显示。

#### Scenario: 移动含截图的便签
- **WHEN** 含截图便签完成移动，当前预览仍匹配同一附件和显示尺寸
- **THEN** 便签使用已有预览像素

#### Scenario: 切换图片或预览尺寸
- **WHEN** 用户切换附件、展开或缩放含图便签
- **THEN** 显示与当前附件和视口对应的预览
