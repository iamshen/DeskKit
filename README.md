# DeskKit

DeskKit 是一款轻量的 **WPS 桌面复刻版**，只做桌面整理和桌面小工具。无需登录，不捆绑办公套件，桌面功能可离线使用。

**公测便携包约 8 MB**。此前版本同时打开格子、便签、待办和日历后，[实测静置内存约 24.6 MB](https://github.com/iamshen/DeskKit/blob/c7e5565afa05994fc342e97cead8c459de45cd77/openspec/changes/archive/2026-12-22-deskkit-app-icon/evidence/performance-summary.json)。

![DeskKit 桌面实拍，展示影展项目的应用快捷方式、文件夹、文档、照片、视频、音频，以及 Alt + X 快捷搜索、周历、待办和便签](docs/images/deskkit-desktop-beta3.png)

## 下载

**Windows x64 公测版 v1.0.22-beta.8** · [下载 MSI](https://github.com/iamshen/DeskKit/releases/download/v1.0.22-beta.8/DeskKit-win-x64.msi) · [下载 ZIP](https://github.com/iamshen/DeskKit/releases/download/v1.0.22-beta.8/DeskKit-win-x64-portable.zip)

[查看所有公测版本及校验文件](https://github.com/iamshen/DeskKit/releases) · [从源码构建](docs/build.md) · [MIT 许可证](LICENSE) · [Code signing policy](docs/code-signing.md)

DeskKit 正在申请 SignPath Foundation 免费代码签名，当前公测包尚未签名。

### 使用 Scoop 安装

```powershell
scoop bucket add iamshen https://github.com/iamshen/scoop-bucket
scoop install iamshen/deskkit
```

更新前先退出 DeskKit，再运行 `scoop update deskkit`。

## 使用

右键点击任务栏通知区的 **DeskKit** 图标。找不到时，先展开隐藏的图标。

- **整理桌面**：选择「一键整理桌面」，也可以「撤销上次整理」。
- **管理格子**：选择「新建格子」或「映射文件夹」，按文档、文件夹、图片等分类查看。
- **快捷搜索**：按 `Alt + X` 搜索文件、便签和待办。
- **记录与提醒**：选择「新建桌面便签」「待办」或「月历」。
