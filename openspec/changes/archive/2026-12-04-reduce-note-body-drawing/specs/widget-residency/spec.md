## ADDED Requirements

### Requirement: 小尺寸便签正文绘制驻留

Markdown 便签 SHALL 保留 DirectWrite 正文排版、颜色和滚动交互。正文绘制目标 SHALL 可用相同的原生窗口口径验证驻留和重绘。

#### Scenario: 正文静置后恢复绘制

- **WHEN** 用户查看、滚动或重新打开 Markdown 正文
- **THEN** 原生窗口展示同一内容与排版，保持其颜色、透明度与交互
