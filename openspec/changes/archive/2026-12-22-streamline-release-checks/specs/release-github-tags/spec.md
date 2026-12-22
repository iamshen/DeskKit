## ADDED Requirements

### Requirement: 发布检查独立于测试目录
构建、打包和发布流程 SHALL 在没有 tests 目录时工作，并从 scripts/checks 运行必要的发布检查。

#### Scenario: 构建公测产物
- **WHEN** 从干净检出构建公测版本
- **THEN** 解决方案仅包含产品项目，发布流程核对图标、版本、安装包、便携包、摘要和分发清单

#### Scenario: 准备签名
- **WHEN** 执行签名演练
- **THEN** 校验签名输入和重组产物，不依赖独立测试工程
