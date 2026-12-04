## ADDED Requirements

### Requirement: 安装态原生输入驻留顺序可诊断
DeskKit SHALL 可在独立 Windows Sandbox 安装验收中复核真实编辑焦点的分阶段工作集。

#### Scenario: 不同功能成为首个原生编辑焦点
- **WHEN** 各功能由冷宿主取得第一个原生编辑焦点并实际输入，再失焦和关闭
- **THEN** 外部探针分别记录焦点、输入、退出与恢复以及原始驻留分类，保留首个控件顺序
