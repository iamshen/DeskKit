# release-github-tags Specification

## Purpose

用正式标签统一 Windows 安装包、便携包和 GitHub 正式版。确保用户从项目首页或托盘获取相同的正式版本，避免将测试包误标为正式发行版。

## Requirements

### Requirement: 标签发布
DeskKit SHALL 按规范 vX.Y.Z 标签构建同版本 MSI 和便携 ZIP，发布 GitHub 正式版并设为 Latest并提供 README 直链。

#### Scenario: 标签发布
- **WHEN** 推送有效正式标签
- **THEN** 生成两个同版包并验证发布条件，普通构建无发布权限。

### Requirement: 公开许可和代码签名政策
项目 SHALL 在首页公开 MIT 许可及 Code signing policy，后续 GitHub 正式发布说明链接该政策，并准确披露签名状态、责任人和更新隐私行为。

#### Scenario: 尚未获批
- **WHEN** 用户查阅首页或新正式发布说明
- **THEN** 能访问签名政策，明确当前未获签名以及自动检查更新的网络行为。

### Requirement: 可执行文件签名元数据
正式构建 SHALL 确保 DeskKit、CLI、Guard 三个程序的产品名均为 DeskKit，产品版本完整一致，文件版本采用 X.Y.(100×(Z+1)).0 映射。

#### Scenario: 元数据不符
- **WHEN** 任一程序缺少或误填上述字段
- **THEN** 打包检查失败且不继续发布。

### Requirement: 签名输入隔离
DeskKit SHALL 独立生成三份 EXE、两个同版自有 DLL 及桌面身份 MSIX 作为签名输入，排除上游 SQLite，保留已签名的清理 DLL。

#### Scenario: 未签名演练
- **WHEN** 手动准备签名输入
- **THEN** 只生成待签工件，未签名文件不能进入签后安装包组装，不调用正式签名或发布。

### Requirement: 工作流运行时和工件传输
构建和签名演练 SHALL 使用原生支持 Node.js 24 的官方操作，演练校验上传再下载的文件名和内容。

#### Scenario: 手动签名演练
- **WHEN** main 上的未签名工件上传成功
- **THEN** 下载后与本轮输入逐个比较名称和 SHA256，缺失、多余或内容不同则失败。

### Requirement: 发布检查独立于测试目录
构建、打包和发布流程 SHALL 在没有 tests 目录时工作，并从 scripts/checks 运行必要的发布检查。

#### Scenario: 构建正式产物
- **WHEN** 从干净检出构建正式版本
- **THEN** 解决方案仅包含产品项目，发布流程核对图标、版本、安装包、便携包、摘要和分发清单

#### Scenario: 准备签名
- **WHEN** 执行签名演练
- **THEN** 校验签名输入和重组产物，不依赖独立测试工程
