## ADDED Requirements

### Requirement: 接收本地图片拖入
便签 SHALL 接收标准 OLE CF_HDROP 本地图片，复制原件并显示。

#### Scenario: 拖入图片
- **WHEN** 来源提供图片文件和复制效果
- **THEN** 便签获得持久附件且保留原文件。

#### Scenario: 非图片文件
- **WHEN** 用户拖入非图片文件
- **THEN** 便签不添加附件。
