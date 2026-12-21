## ADDED Requirements

### Requirement: 便签预览缓存尺寸评估

预览缓存优化 SHALL 以实际 WIC 缩放的像素和当前可见区域为基准，保留原图和显示效果。

#### Scenario: 核算无损索引潜力

- **WHEN** 比较截图、文字和复杂图片缓存
- **THEN** 计入调色板及行对齐，超出索引范围时不量化颜色
