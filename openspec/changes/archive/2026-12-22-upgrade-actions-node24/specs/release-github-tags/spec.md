## ADDED Requirements

### Requirement: 工作流运行时和工件传输
构建和签名演练 SHALL 使用原生支持 Node.js 24 的官方操作，演练校验上传再下载的文件名和内容。

#### Scenario: 手动签名演练
- **WHEN** main 上的未签名工件上传成功
- **THEN** 下载后与本轮输入逐个比较名称和 SHA256，缺失、多余或内容不同则失败。
