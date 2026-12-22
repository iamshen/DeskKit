# 统一三个程序的签名元数据

提案名称（英文）：`2026-12-22-align-signing-metadata`

创建日期：2026-12-22

## Why

SignPath 要求同次构建的产品名称与版本一致。已发布 CLI 使用程序集名，守护程序没有版本资源，现有发布检查无法发现这些问题。

## What Changes

CLI 指定产品名，守护程序使用同一构建版本，发布时校验三个 EXE。

## Capabilities

- release-github-tags

## Impact

App 发布目标、Host 原生资源、Cli 属性、发布校验及签名文档。
同步 README 下载区申请状态，明确未签名，提供审核入口。
