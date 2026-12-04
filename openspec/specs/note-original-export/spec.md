# note-original-export Specification

## Purpose

用户在便签灯箱中查看的是按窗口尺寸解码的预览。另存操作应读取当前选中的磁盘原件，保留用户粘贴图片的原始尺寸、像素内容、编码和附加信息。

## Requirements

### Requirement: 另存当前便签图片原件
便签 SHALL 在放大视图提供另存原图。

#### Scenario: 保存原件
- **WHEN** 用户选择保存路径
- **THEN** 目标文件与当前附件原件字节一致，取消时不写入。
