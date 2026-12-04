# portable-release Specification

## Purpose

将当前源码的 Windows x64 Native AOT 宿主、恢复守护、命令行、SQLite 库及便携标记打成可解压运行的产品包，支持隔离数据和缓存目录。

## Requirements

### Requirement: 发布可独立运行的便携包
DeskKit SHALL 从当前源码打包 Windows x64 Native AOT 宿主、守护、CLI、SQLite 原生库和便携标记，解压后支持正常入口与本地数据读写。

#### Scenario: 在独立目录运行
- **WHEN** 用户将发布包解压到可写目录并启动 DeskKit.exe
- **THEN** 宿主可被随包 CLI 查询，数据库和缓存位于便携目录。
