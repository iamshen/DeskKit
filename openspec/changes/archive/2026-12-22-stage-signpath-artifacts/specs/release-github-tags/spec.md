## ADDED Requirements

### Requirement: 签名输入隔离
DeskKit SHALL 独立生成三份 EXE、两个同版自有 DLL 及桌面身份 MSIX 作为签名输入，排除上游 SQLite，保留已签名的清理 DLL。

#### Scenario: 未签名演练
- **WHEN** 手动准备签名输入
- **THEN** 只生成待签工件，未签名文件不能进入签后安装包组装，不调用正式签名或发布。
