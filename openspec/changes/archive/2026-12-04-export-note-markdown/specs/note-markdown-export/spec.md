## ADDED Requirements

### Requirement: 导出便签为 Markdown
便签 SHALL 在 Windows 保存对话框选择目标后导出当前正文，保留 Markdown 标记并引用关联本地原图。

#### Scenario: 便签包含附件
- **WHEN** 用户导出带图片的便签
- **THEN** UTF-8 文件包含编辑框中的文字和可解析的附件链接。

#### Scenario: 取消
- **WHEN** 用户取消保存
- **THEN** 不生成导出文件。
