## ADDED Requirements

### Requirement: 可见轻办公窗口的静置绘制资源

便签、待办与月历 SHALL 在静置时释放自身可重建的绘图资源，并在后续绘制恢复时保留原可见结果与交互。

#### Scenario: 静置后重绘

- **WHEN** 原生窗口静置之后执行新的绘制或交互
- **THEN** 保留原显示和交互状态，并重建对应的 Direct2D 或 DirectWrite 资源
