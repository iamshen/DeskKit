# audit-desktop-ui Specification

## Purpose

桌匣的六类界面采用自绘和原生控件，维护者需要从相同入口对照不同主题、窗口宽度和交互状态，区分已证实的界面偏差与尚待复核的风险。

## Requirements

### Requirement: 记录桌面界面一致性审计
DeskKit SHALL 按 DESIGN.md 记录操作路径、截图、代码依据、问题影响、分批提案与未覆盖项。

#### Scenario: 记录桌面界面一致性审计
- **WHEN** 维护者核对一个界面的行为
- **THEN** 能找到复现条件、相关证据和负责修复的提案或保留差异的依据
