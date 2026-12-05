## ADDED Requirements

### Requirement: 图片便签编解码器生命周期对照

DeskKit SHALL 在评估释放图片编解码器时使用真实图片的原生预览，分开记录模块映射、实际驻留和图片操作的可见结果。

#### Scenario: 同一图片工作流进行编解码器清退对照
- **WHEN** 在 WIC 引用释放且原 STA 可用时对照 COM 清退
- **THEN** 报告首次、连续图片操作、空闲后再次解码、调整大小和关窗结果
