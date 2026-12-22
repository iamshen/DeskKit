# 更新第八次公测下载入口

日期 2026-12-22

## Why

本地 main 已整合窗口、设置和控件的多批改进。仓库首页仍指向第七次公测包。同步两种安装方式的直链，方便用户直接获取新界面并核验文件。

## What Changes

README 必须（MUST）同时指向 v1.0.22-beta.8 的 MSI 和便携 ZIP，标签与发布提交一致，只发布预发布版。

## Capabilities

### New Capabilities

- `publish-beta-eight` 更新第八次公测下载入口

## Impact

核对远端 main 和标签，验证构建与版本，快进合并并推送 main 后再推送新附注标签。由现有 Actions 生成安装包、便携包和校验文件。
