## MODIFIED Requirements

### Requirement: 映像布局对照核对真实驻留
当 DeskKit 评估用执行轨迹优化原生映像布局时，SHALL 检查排序实际进入发布物，并用未经剔页的正常功能路径核对原始驻留。

#### Scenario: 启动与四窗布局对照
- **WHEN** 使用实际启动和四窗交互轨迹生成候选 Native AOT 布局
- **THEN** 报告同源发布物的主程序映像页、宿主和守护工作集合计及实际交互，区分文件体积和工作集变化

#### Scenario: 运行归档的布局对照流程
- **WHEN** 使用归档探针复验同源 Native AOT 发布物
- **THEN** 通过共享的 Windows 驻留页采样入口取得首次、四窗和最终静置的实际 EXE 区段驻留与进程工作集
