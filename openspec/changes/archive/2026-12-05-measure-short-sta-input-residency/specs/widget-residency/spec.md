## ADDED Requirements

### Requirement: 原生编辑辅助 STA 的退出驻留可验证
DeskKit 在评估将编辑控件放入短寿命 STA 时 SHALL 对照实际输入与线程退出后的完整进程驻留。

#### Scenario: 同一进程内编辑器关闭与 STA 退出
- **WHEN** 原生 EDIT 在主 STA 或辅助 STA 接受真实焦点和键入
- **THEN** 区分窗口关闭、辅助线程退出和最终静置，保留主 STA 的 OLE 注册与实际输入映像工作集
