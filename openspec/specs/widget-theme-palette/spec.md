# widget-theme-palette Specification

## Purpose

在月历和待办的绘制期间复用 Windows 应用主题色板，使原生控件在通知后保留状态并按当前主题重绘。

## Requirements

### Requirement: 月历与待办系统色板
月历日期按钮和待办列表 SHALL 在同一渲染器生命周期复用系统色板，并 SHALL 在 Windows 主题变更与面板重开时使用最新的应用主题。

#### Scenario: 系统主题变更时已显示嵌入面板
- **WHEN** 月历和待办显示在桌面且收到 Windows 应用主题变更
- **THEN** 现存面板使用新的色板重绘并保留原生控件、焦点及可访问名称
