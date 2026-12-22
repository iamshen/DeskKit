# 准备 SignPath 两阶段签名工件

提案名称（英文）：`2026-12-22-stage-signpath-artifacts`

创建日期：2026-12-22

## Why

免费签名申请已经提交。现有公测脚本直接生成安装包，两个自有原生 DLL 没有统一版本信息，且打包会重新编译清理 DLL，无法保留签名。

## What Changes

独立准备三 EXE、两 DLL 和身份包，验证返回文件后再组装 MSI，提供只读手动演练和审批后接入指引。保持普通发布不变。

## Capabilities

- release-github-tags

## Impact

打包脚本、原生资源、冒烟、工作流及文档。无正式签名请求或发布。
