# fence-positioning Specification

## Purpose

让 DeskKit 用户直接调整桌面格子的位置和范围，在不同显示器布局中保留调整结果，并可锁定格子防止误移动和缩放。

## Requirements

### Requirement: 交互调整格子布局
DeskKit SHALL 支持标题栏拖动、八方向缩放、边缘与网格吸附、锁定格子，并持久化交互结束后的布局。
#### Scenario: 用户调整格子
- **WHEN** 用户拖动未锁定的格子标题栏或边角
- **THEN** 格子实时调整并在释放后保存布局
#### Scenario: 锁定或取消
- **WHEN** 格子已锁定或用户按 Esc 取消手势
- **THEN** 格子保留起始布局

#### Scenario: 跨显示器移动
- **WHEN** 用户将格子移到另一个显示器并释放鼠标
- **THEN** 以目标显示器的设备标识和实际 DPI 保存 96 DPI 逻辑范围，原显示器快照释放该格子，其他格子保留

#### Scenario: 重启后保留控制状态
- **WHEN** 用户锁定格子并重新启动 DeskKit
- **THEN** 格子恢复保存的位置和大小，标题菜单显示锁定状态，移动和缩放保持禁用直至解锁
