# DeskKit

DeskKit 是一款轻量的 **WPS 桌面复刻版**，只做桌面整理和桌面小工具。无需登录，不捆绑办公套件，桌面功能可离线使用。

**公测便携包约 8 MB**。此前版本同时打开格子、便签、待办和日历后，[实测静置内存约 24.6 MB](openspec/changes/archive/2026-12-22-deskkit-app-icon/evidence/performance-summary.json)。

![DeskKit 桌面实拍，展示分类格子、周历、便签和待办](openspec/changes/archive/2026-12-21-align-local-desktop/evidence/accepted-widgets-desktop.png)

## 下载

**Windows x64 公测版 v1.0.22-beta.2** · [下载安装版 MSI](https://github.com/iamshen/DeskKit/releases/download/v1.0.22-beta.2/DeskKit-win-x64.msi) · [下载便携版 ZIP](https://github.com/iamshen/DeskKit/releases/download/v1.0.22-beta.2/DeskKit-win-x64-portable.zip)

[查看所有公测版本及校验文件](https://github.com/iamshen/DeskKit/releases) · [从源码构建](docs/build.md)

- **安装版**：双击 MSI 安装，从开始菜单打开 DeskKit。
- **便携版**：将 ZIP 完整解压到可写目录，双击 `DeskKit.exe`。

公测版启动一分钟后自动检查，此后每 24 小时检查一次。也可以右键托盘图标选择 **检查更新**。确认后自动下载并校验，升级完成后重启。便携版保留原目录中的数据。

## 使用

右键点击任务栏通知区的 **DeskKit** 图标。找不到时，先展开隐藏的图标。

- **整理桌面**：选择「一键整理桌面」，也可以「撤销上次整理」。
- **管理格子**：选择「新建格子」或「映射文件夹」，按文档、文件夹、图片等分类查看。
- **快捷搜索**：按 `Alt + X` 搜索文件、便签和待办。
- **记录与提醒**：选择「新建桌面便签」「待办」或「月历」。
