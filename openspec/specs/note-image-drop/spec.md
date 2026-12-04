# note-image-drop Specification

## Purpose

便签支持用户从其他应用拖入本地图片，拖入的文件作为便签附件复制到数据目录，保留源文件，并复用现有的预览、持久化与原图另存能力。

## Requirements

### Requirement: 接收本地图片拖入
便签 SHALL 接收标准 OLE CF_HDROP 本地图片，复制原件并显示。

#### Scenario: 拖入图片
- **WHEN** 来源提供图片文件和复制效果
- **THEN** 便签获得持久附件且保留原文件。

#### Scenario: 非图片文件
- **WHEN** 用户拖入非图片文件
- **THEN** 便签不添加附件。

#### Scenario: 从 Explorer 拖入独立便签
- **WHEN** 用户把本地图片从 Explorer 拖到独立置顶便签并固定便签显示器
- **THEN** 宿主退出再启动后恢复附件和固定位置，来源文件字节保持一致。
