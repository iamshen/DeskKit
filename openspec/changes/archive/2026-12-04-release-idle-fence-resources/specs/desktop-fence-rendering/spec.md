## ADDED Requirements

### Requirement: 静置绘制资源生命周期

DeskKit SHALL 在格子静置时释放可重建的绘制资源，并保留最后已呈现的帧。

#### Scenario: 格子空闲后再次交互

- **WHEN** 格子在呈现后保持静置，然后因交互或数据变动需要重绘
- **THEN** 格子保持可见并按需重建绘制资源，继续使用可用的 Direct2D 硬件目标
