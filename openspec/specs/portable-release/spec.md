# portable-release Specification

## Purpose

将当前源码的 Windows x64 Native AOT 宿主、恢复守护、命令行、SQLite 库及便携标记打成可解压运行的产品包，支持隔离数据和缓存目录。

## Requirements

### Requirement: 发布可独立运行的便携包
DeskKit SHALL 从当前源码打包 Windows x64 Native AOT 宿主、守护、CLI、SQLite 原生库和便携标记，解压后支持正常入口与本地数据读写。

#### Scenario: 在独立目录运行
- **WHEN** 用户将发布包解压到可写目录并启动 DeskKit.exe
- **THEN** 宿主可被随包 CLI 查询，数据库和缓存位于便携目录。

### Requirement: 搜索冒烟使用配套便携程序
DeskKit 的搜索冒烟 SHALL 优先使用指定宿主同目录的发布 CLI 创建测试资料。

#### Scenario: 使用解压便携包
- **WHEN** 指定包中的宿主且同目录存在 CLI
- **THEN** 以同包 CLI 填充临时资料并在指定宿主执行查询。

### Requirement: 同源原生守护可重复构建

发布构建 SHALL 在源码和工具链相同的条件下生成字节一致的 DeskKit.Guard.exe。

#### Scenario: 独立构建守护

- **WHEN** 在不同时间和输出目录重建守护
- **THEN** 两个 EXE 的 SHA-256 相同。

### Requirement: 发行包正常挂载回归

发行验证 SHALL 使用同源便携包和安装包核对已整理用户桌面的格外文件。

#### Scenario: 实装和格外文件

- **WHEN** 正常挂载清洁安装和已整理的隔离桌面
- **THEN** 保存实装工作集、像素、恢复、原位升级和格外文件可访问性证据
