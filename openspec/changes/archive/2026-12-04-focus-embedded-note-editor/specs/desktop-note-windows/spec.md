## ADDED Requirements

### Requirement: 嵌入便签的正文点击编辑
DeskKit SHALL 在用户点击自身嵌入便签的正文时，让该原生 EDIT 接收键盘输入。

#### Scenario: 从另一窗口切换到嵌入便签
- **WHEN** 用户点击露出的桌面便签正文
- **THEN** 对应便签接收和保存输入，其他应用仍可通过正常输入重新取得焦点
